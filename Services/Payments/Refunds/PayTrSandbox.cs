using System.Data;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Server.Security;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record SandboxRequest(long AmountMinor, string Reason, string IdempotencyKey);

public sealed class PayTrSandbox(AppDbContext db, PayTrOptions options)
{
    public static Task InitializeAsync(AppDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync("""
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_TestRefund_OneActive"
              ON "PaymentRefunds" ("PaymentId")
              WHERE "IsTestMode" AND "Status" IN ('Requested','Approved','Processing','Unknown');
            CREATE TABLE IF NOT EXISTS "RefundDecisions" (
              "RefundId" BIGINT PRIMARY KEY REFERENCES "PaymentRefunds" ("Id"),
              "AdminId" INTEGER NOT NULL,
              "Approved" BOOLEAN NOT NULL,
              "Reason" VARCHAR(500) NOT NULL,
              "CreatedAtUtc" TIMESTAMP WITH TIME ZONE NOT NULL
            );
            CREATE TABLE IF NOT EXISTS "TestSellerDrafts" (
              "TransferId" VARCHAR(60) PRIMARY KEY,
              "PaymentId" BIGINT NOT NULL REFERENCES "PaymentTransactions" ("Id"),
              "ShopId" INTEGER NOT NULL,
              "SellerMinor" BIGINT NOT NULL CHECK ("SellerMinor" > 0),
              "CommissionMinor" BIGINT NOT NULL CHECK ("CommissionMinor" >= 0),
              "WithholdingMinor" BIGINT NOT NULL CHECK ("WithholdingMinor" >= 0),
              "AdminId" INTEGER NOT NULL,
              "CreatedAtUtc" TIMESTAMP WITH TIME ZONE NOT NULL,
              "VoidedAtUtc" TIMESTAMP WITH TIME ZONE NULL,
              UNIQUE ("PaymentId","ShopId")
            );
            CREATE TABLE IF NOT EXISTS "TestSellerBalances" (
              "RefundId" BIGINT NOT NULL REFERENCES "PaymentRefunds" ("Id"),
              "ShopId" INTEGER NOT NULL,
              "GrossMinor" BIGINT NOT NULL CHECK ("GrossMinor" >= 0),
              "CommissionMinor" BIGINT NOT NULL CHECK ("CommissionMinor" >= 0),
              "WithholdingMinor" BIGINT NOT NULL CHECK ("WithholdingMinor" >= 0),
              PRIMARY KEY ("RefundId","ShopId"),
              CHECK ("GrossMinor" >= "CommissionMinor" + "WithholdingMinor")
            )
            """, ct);

    private IQueryable<PaymentRefund> Records => db.PaymentRefunds.AsNoTracking()
        .Where(x => x.IsTestMode && x.Currency == "TRY" && db.PaymentTransactions.Any(p =>
            p.Id == x.PaymentId && p.BuyerUserId == x.RequestedByUserId && p.IsTestMode &&
            p.Provider == "PayTR" && p.Currency == "TRY" && p.Purpose == "PetShopOrder"));

    private Task<bool> AccountExistsAsync(int id, CancellationToken ct) =>
        db.Users.AnyAsync(x => x.Id == id, ct);

    private Task<bool> AdminAsync(int id, CancellationToken ct) =>
        db.Users.AnyAsync(x => x.Id == id && x.IsAdmin, ct);

    public static void Map(RouteGroupBuilder group)
    {
        group.RequireAuthorization();
        group.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            http.Response.Headers.CacheControl = "no-store";
            if (AuthenticatedUser.GetUserId(http.User) is not int uid)
                return Results.Unauthorized();
            var service = http.RequestServices.GetRequiredService<PayTrSandbox>();
            if (!service.Enabled) return Results.StatusCode(503);
            if (!await service.AccountExistsAsync(uid, http.RequestAborted))
                return Results.Unauthorized();
            try { return await next(ctx); }
            catch (Exception e) when (PayTrRefundConflictRules.IsWriteConflict(e))
            {
                return Results.Conflict();
            }
        });
        group.MapPayTrRefundReadEndpoints(true);
        group.MapPost(PayTrRefundRoutes.History, (HttpContext http, long paymentId,
            SandboxRequest body, PayTrSandbox service, CancellationToken ct) =>
            service.RequestAsync(AuthenticatedUser.GetUserId(http.User) ?? 0, paymentId, body, ct));

        var finance = group.MapGroup("/admin/payments").RequireAuthorization("AdminOnly");
        finance.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            var service = http.RequestServices.GetRequiredService<PayTrSandbox>();
            if (AuthenticatedUser.GetUserId(http.User) is not int uid ||
                !await service.AdminAsync(uid, http.RequestAborted)) return Results.Forbid();
            return await next(ctx);
        });
        finance.MapPost("/{paymentId:long}/reconcile", (long paymentId, HttpContext http,
            PayTrSandbox service, PayTrStatusClient client, CancellationToken ct) =>
            service.RecoverAsync(AuthenticatedUser.GetUserId(http.User) ?? 0, paymentId, client, ct));
        finance.MapPost("/{paymentId:long}/seller-drafts", (long paymentId, HttpContext http,
            Dictionary<int, SellerDeductions> fees, PayTrSandbox service, CancellationToken ct) =>
            service.DraftAsync(AuthenticatedUser.GetUserId(http.User) ?? 0, paymentId, fees, ct));
        finance.MapGet("/{paymentId:long}/seller-drafts", (long paymentId,
            PayTrSandbox service, CancellationToken ct) => service.DraftHistoryAsync(paymentId, ct));
        var admin = finance.MapGroup("/refunds");
        admin.MapGet("/ledger", async (PayTrSandbox service, long? before, CancellationToken ct) =>
            await service.LedgerAsync(before ?? long.MaxValue, ct));
        admin.MapGet("", async (PayTrSandbox service, long? after, CancellationToken ct) =>
        {
            if (after < 0) return Results.BadRequest();
            var cursor = after ?? 0;
            var rows = await service.Records.Where(x => x.Status == "Requested" && x.Id > cursor)
                .OrderBy(x => x.Id).Take(100)
                .Select(x => new { x.Id, x.PaymentId, x.AmountMinor, x.Reason, x.CreatedAtUtc })
                .ToListAsync(ct);
            return Results.Ok(rows);
        });
        admin.MapGet("/{refundId:long}/audit", async (long refundId, PayTrSandbox service,
            CancellationToken ct) => await service.AuditAsync(refundId, ct) is { } item
                ? Results.Ok(item) : Results.NotFound());
        admin.MapPost("/{refundId:long}/decision", (HttpContext http, long refundId,
            PayTrRefundAdminDecision body, PayTrSandbox service, CancellationToken ct) =>
            service.DecideAsync(AuthenticatedUser.GetUserId(http.User) ?? 0, refundId, body, ct));
    }

    public async Task<IResult> RecoverAsync(int admin, long id, PayTrStatusClient client, CancellationToken ct)
    {
        if (!Enabled || !options.IsConfigured || !options.TestMode ||
            Environment.GetEnvironmentVariable("PAYTR_TEST_STATUS_ENABLED") != "true")
            return Results.StatusCode(503);
        if (id <= 0) return Results.BadRequest();
        if (!await AdminAsync(admin, ct)) return Results.Forbid();
        var snapshot = await db.PaymentTransactions.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.IsTestMode && x.Provider == "PayTR" && x.Currency == "TRY" &&
            x.Purpose == "PetShopOrder", ct);
        if (snapshot == null) return Results.NotFound();
        if (snapshot.BuyerUserId == admin) return Results.Forbid();
        if (snapshot.Status != "Pending" || snapshot.AmountMinor <= 0 ||
            snapshot.CheckoutStatus is not ("Unknown" or "TokenIssued" or "Processing" or "Failed") ||
            snapshot.PaidAtUtc != null || snapshot.FailedAtUtc != null || snapshot.RefundedAtUtc != null ||
            snapshot.LastCallbackAtUtc != null || snapshot.ReceivedAmountMinor != null) return Results.Conflict();

        PayTrVerifiedStatus? result;
        try { result = await client.QueryAsync(snapshot, ct); }
        catch (Exception ex) when (ex is HttpRequestException or IOException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Results.StatusCode(503);
        }
        if (result == null || !result.IsTestMode || result.MerchantOid != snapshot.MerchantOid ||
            result.AmountMinor != snapshot.AmountMinor || result.TotalMinor != snapshot.AmountMinor)
            return Results.Conflict();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await AdminAsync(admin, ct)) return Results.Forbid();
        var target = await new PayTrPaymentTargetService(db).GetAsync(snapshot.BuyerUserId,
            snapshot.Purpose, snapshot.ReferenceId, ct);
        if (target?.AmountMinor != snapshot.AmountMinor ||
            await db.PaymentTransactions.AnyAsync(x => x.IsTestMode && x.Id != id &&
                x.Purpose == snapshot.Purpose && x.ReferenceId == snapshot.ReferenceId &&
                (x.Status != "Failed" || x.ReceivedAmountMinor == null || x.ReceivedAmountMinor != 0), ct))
            return Results.Conflict();
        var now = DateTime.UtcNow;
        var count = await db.PaymentTransactions.Where(x => x.Id == id && x.IsTestMode &&
            x.Status == "Pending" && x.MerchantOid == snapshot.MerchantOid &&
            x.Purpose == snapshot.Purpose && x.ReferenceId == snapshot.ReferenceId &&
            x.BuyerUserId == snapshot.BuyerUserId && x.AmountMinor == snapshot.AmountMinor &&
            x.Provider == "PayTR" && x.Currency == "TRY" && x.LastCallbackAtUtc == null &&
            x.PaidAtUtc == null && x.FailedAtUtc == null && x.RefundedAtUtc == null &&
            x.ReceivedAmountMinor == null && x.CheckoutAttemptId == snapshot.CheckoutAttemptId)
            .ExecuteUpdateAsync(u=>u.SetProperty(x=>x.Status,"Paid")
                .SetProperty(x=>x.ReceivedAmountMinor,result.TotalMinor)
                .SetProperty(x=>x.PaidAtUtc,now),ct);
        if (count != 1) return Results.Conflict();
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private IQueryable<TestSellerDraft> Drafts(long paymentId) =>
        db.TestSellerDrafts.AsNoTracking().Where(x => x.PaymentId == paymentId)
            .OrderBy(x => x.ShopId);

    public async Task<IResult> DraftHistoryAsync(long paymentId, CancellationToken ct)
    {
        if (!Enabled) return Results.StatusCode(503);
        if (paymentId <= 0) return Results.BadRequest();
        var rows = await (from draft in Drafts(paymentId)
            join payment in db.PaymentTransactions on draft.PaymentId equals payment.Id
            where payment.IsTestMode && payment.Provider == "PayTR" && payment.Currency == "TRY"
            select new
            {
                draft.TransferId, draft.PaymentId, draft.ShopId, draft.SellerMinor,
                draft.CommissionMinor, draft.WithholdingMinor, draft.AdminId,
                draft.CreatedAtUtc, draft.VoidedAtUtc,
                Status = draft.VoidedAtUtc != null ? "Voided" :
                    payment.Status != "Paid" || db.PaymentRefunds.Any(x => x.PaymentId == payment.Id &&
                        x.Status != "Rejected" && x.Status != "Failed") ? "OnHold" : "Draft"
            }).ToListAsync(ct);
        return Results.Ok(rows);
    }

    public async Task<IResult> DraftAsync(int admin, long id, Dictionary<int, SellerDeductions> fees,
        CancellationToken ct)
    {
        if (!Enabled) return Results.StatusCode(503);
        if (id <= 0 || fees.Count is < 1 or > 100) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await AdminAsync(admin, ct)) return Results.Forbid();
        var buyer = await db.PaymentTransactions.Where(x => x.Id == id && x.IsTestMode)
            .Select(x => x.BuyerUserId).SingleOrDefaultAsync(ct);
        if (buyer <= 0) return Results.NotFound();
        if (buyer == admin) return Results.Forbid();
        IReadOnlyList<PayTrSellerTransfer> plans;
        try { plans = await PayTrSellerTransfer.PreviewAsync(db, id, fees, ct); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or OverflowException)
        {
            return Results.Conflict();
        }
        var existing = await Drafts(id).ToListAsync(ct);
        if (existing.Count > 0)
        {
            bool same = existing.Count == plans.Count && existing.Zip(plans).All(pair =>
                pair.First.VoidedAtUtc == null && pair.First.TransferId == pair.Second.TransferId &&
                pair.First.SellerMinor == pair.Second.SellerMinor &&
                pair.First.CommissionMinor == pair.Second.CommissionMinor &&
                pair.First.WithholdingMinor == fees[pair.Second.ShopId].WithholdingMinor);
            return same ? Results.Ok(existing) : Results.Conflict();
        }
        var now = DateTime.UtcNow;
        var rows = plans.Select(plan => new TestSellerDraft
        {
            PaymentId = id, ShopId = plan.ShopId, TransferId = plan.TransferId,
            SellerMinor = plan.SellerMinor, CommissionMinor = plan.CommissionMinor,
            WithholdingMinor = fees[plan.ShopId].WithholdingMinor, AdminId = admin, CreatedAtUtc = now
        }).ToList();
        db.TestSellerDrafts.AddRange(rows);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(rows);
    }

    internal async Task<IResult> LedgerAsync(long before, CancellationToken ct)
    {
        if (!Enabled || before <= 0) return Results.BadRequest();
        var entries = await (from row in Records
            join audit in db.RefundDecisions on row.Id equals audit.RefundId
            where row.Id < before
            orderby row.Id descending
            select new { row.Id, row.PaymentId, row.AmountMinor, row.Currency,
                row.Status, row.CreatedAtUtc, audit.AdminId, audit.Approved,
                DecisionAtUtc = audit.CreatedAtUtc,
                RefundedMinor = audit.Approved && row.Status == "Succeeded" ? row.AmountMinor : 0 })
            .Take(100).ToListAsync(ct);
        var ids = entries.Select(x => x.Id).ToList();
        var balances = await db.TestSellerBalances.AsNoTracking().Where(x => ids.Contains(x.RefundId))
            .OrderBy(x => x.ShopId).ToListAsync(ct);
        return Results.Ok(entries.Select(x => new
        {
            x.Id, x.PaymentId, x.AmountMinor, x.Currency, x.Status, x.CreatedAtUtc,
            x.AdminId, x.Approved, x.DecisionAtUtc, x.RefundedMinor,
            SellerBalances = balances.Where(b => b.RefundId == x.Id)
        }));
    }

    private bool Enabled => options.RefundSandbox && new PayTrRefundApiOptions().ReadEnabled;

    private Task<RefundAudit?> AuditAsync(long id, CancellationToken ct) =>
        db.RefundDecisions.AsNoTracking().SingleOrDefaultAsync(a =>
            a.RefundId == id && Records.Any(x => x.Id == id), ct);

    private async Task<PaymentTransaction?> PaymentAsync(int user, long id, CancellationToken ct)
    {
        var p = await db.PaymentTransactions.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.IsTestMode && x.Provider == "PayTR" && x.Currency == "TRY" &&
            x.Purpose == "PetShopOrder" && x.BuyerUserId == user && x.PaidAtUtc != null &&
            x.ReceivedAmountMinor == x.AmountMinor && x.AmountMinor > 0 &&
            db.Orders.Any(o => o.Id == x.ReferenceId && o.UserId == user), ct);
        return p != null && PayTrPaymentRules.MatchesEnvironment(p.MerchantOid, true) ? p : null;
    }

    public async Task<IResult> RequestAsync(int user, long id, SandboxRequest body, CancellationToken ct)
    {
        if (!Enabled) return Results.StatusCode(503);
        var identity = new PayTrRefundRequestIdentity(user, id, body.AmountMinor,
            body.Reason, body.IdempotencyKey);
        if (!identity.IsValid()) return Results.BadRequest();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var payment = await PaymentAsync(user, id, ct);
        if (payment == null) return Results.NotFound();
        var reference = "TST" + Guid.Parse(body.IdempotencyKey).ToString("N");
        var prior = await Records.SingleOrDefaultAsync(x => x.ReferenceNo == reference, ct);
        if (prior != null)
            return prior.PaymentId == id && prior.RequestedByUserId == user &&
                prior.AmountMinor == body.AmountMinor && prior.Reason == body.Reason.Trim()
                ? Results.Ok(Public(prior)) : Results.Conflict();

        // SANDBOX REFUND TRANSFER GUARD
        if (!await LoyalAnimal.Server.Services.Payments.Transfers
            .PayTrRefundTransferGuard.CanReserveRefundAsync(
                db, id, true, ct))
            return Results.Conflict();

        var balance = await new PayTrRefundBalanceService(db).GetAsync(id, ct, true);
        if (balance.ReservedMinor != 0 || body.AmountMinor > balance.RemainingForTest(payment))
            return Results.Conflict();

        var refund = new PaymentRefund { PaymentId = id, RequestedByUserId = user,
            AmountMinor = body.AmountMinor, Reason = body.Reason.Trim(),
            ReferenceNo = reference, IsTestMode = true };
        db.PaymentRefunds.Add(refund);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(Public(refund));
    }

    private static PayTrRefundPublicResponse Public(PaymentRefund x) =>
        new(x.Id, x.PaymentId, x.AmountMinor, x.Currency, x.Status, x.CreatedAtUtc, x.CompletedAtUtc);

    private async Task<bool> StageBalancesAsync(PaymentTransaction payment, long refundId,
        long remaining, Dictionary<int, SellerBalanceInput>? supplied, CancellationToken ct)
    {
        var drafts = await Drafts(payment.Id).ToListAsync(ct);
        // Never guess which seller funded an unallocated partial refund.
        if (drafts.Count == 0) return supplied == null;
        if (remaining > 0 && supplied == null) return false;
        if (supplied != null && supplied.Count != drafts.Count) return false;
        var previousId = await Records.Where(x => x.PaymentId == payment.Id && x.Id != refundId && x.Status == "Succeeded")
            .MaxAsync(x => (long?)x.Id, ct);
        var prior = previousId.HasValue
            ? await db.TestSellerBalances.AsNoTracking().Where(x => x.RefundId == previousId.Value)
                .ToDictionaryAsync(x => x.ShopId, ct)
            : null;
        if (remaining > 0 && prior != null && prior.Count != drafts.Count) return false;
        var rows = new List<TestSellerBalance>();
        long unallocated = remaining;
        var percent = Environment.GetEnvironmentVariable("PAYTR_SELLER_COMMISSION_PERCENT");
        foreach (var draft in drafts)
        {
            var input = new SellerBalanceInput(0, 0, 0);
            if (supplied != null && (!supplied.TryGetValue(draft.ShopId, out input) || input == null))
                return false;
            var last = prior?.GetValueOrDefault(draft.ShopId);
            if (remaining > 0 && prior != null && last == null) return false;
            long max = last?.GrossMinor ?? checked(draft.SellerMinor + draft.CommissionMinor + draft.WithholdingMinor);
            if (input.GrossMinor < 0 || input.GrossMinor > max || input.GrossMinor > unallocated ||
                input.WithholdingMinor < 0 || input.WithholdingMinor > input.GrossMinor) return false;
            long commission;
            try
            {
                commission = input.GrossMinor == 0 ? input.CommissionMinor ?? 0 :
                    PayTrSellerTransfer.Commission(input.GrossMinor, input.CommissionMinor, percent);
            }
            catch (InvalidOperationException) { return false; }
            if (commission < 0 || commission > input.GrossMinor - input.WithholdingMinor ||
                input.GrossMinor - commission - input.WithholdingMinor > (last?.NetMinor ?? draft.SellerMinor))
                return false;
            unallocated -= input.GrossMinor;
            rows.Add(new TestSellerBalance { RefundId = refundId, ShopId = draft.ShopId,
                GrossMinor = input.GrossMinor, CommissionMinor = commission, WithholdingMinor = input.WithholdingMinor });
        }
        if (unallocated != 0) return false;
        db.TestSellerBalances.AddRange(rows);
        return true;
    }

    public async Task<IResult> DecideAsync(int admin, long id, PayTrRefundAdminDecision body, CancellationToken ct)
    {
        if (!Enabled) return Results.StatusCode(503);
        if (id <= 0 || !PayTrRefundAdminDecisionRules.IsValid(body)) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (admin <= 0 || !await AdminAsync(admin, ct)) return Results.Forbid();
        var row = await Records.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row == null) return Results.NotFound();
        if (row.RequestedByUserId == admin) return Results.Forbid();
        if (row.Status != "Requested" || row.AmountMinor <= 0) return Results.Conflict();
        var now = DateTime.UtcNow;
        if (!PayTrRefundIntegrityRules.HasValidTimestamps(row) || row.CreatedAtUtc > now)
            return Results.Conflict();
        bool approved = body.Approve!.Value;
        PaymentTransaction? settled = null;
        long remainingAfter = 0;
        if (approved)
        {
            var p = await PaymentAsync(row.RequestedByUserId, row.PaymentId, ct);
            if (p == null || p.Status is not ("Paid" or "PartiallyRefunded")) return Results.Conflict();
            // SANDBOX APPROVAL TRANSFER GUARD
            if (!await LoyalAnimal.Server.Services.Payments.Transfers
                .PayTrRefundTransferGuard.CanReserveRefundAsync(
                    db, p.Id, true, ct))
                return Results.Conflict();

            var balance = await new PayTrRefundBalanceService(db).GetAsync(p.Id, ct, true);
            var remaining = balance.RemainingForTest(p);
            if (balance.ReservedMinor != row.AmountMinor || row.AmountMinor > remaining)
                return Results.Conflict();
            settled = p;
            remainingAfter = remaining - row.AmountMinor;
            bool full = remainingAfter == 0;
            var changed = await db.PaymentTransactions.Where(x => x.Id == p.Id && x.IsTestMode &&
                x.Status == p.Status).ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.Status, full ? "Refunded" : "PartiallyRefunded")
                    .SetProperty(x => x.RefundedAtUtc, full ? now : (DateTime?)null), ct);
            if (changed != 1) return Results.Conflict();
            await db.TestSellerDrafts.Where(x => x.PaymentId == p.Id && x.VoidedAtUtc == null)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.VoidedAtUtc, now), ct);
        }
        // Simulate completion only for sandbox rows. No provider call.
        var count = await db.PaymentRefunds.Where(x => x.Id == id && x.IsTestMode &&
            x.Status == "Requested" && x.StartedAtUtc == null && x.CompletedAtUtc == null)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, approved ? "Succeeded" : "Rejected")
                .SetProperty(x => x.StartedAtUtc, approved ? now : (DateTime?)null)
                .SetProperty(x => x.CompletedAtUtc, now), ct);
        if (count != 1) return Results.Conflict();
        if (settled != null && !await StageBalancesAsync(settled, id, remainingAfter, body.RemainingByShop, ct))
            return Results.Conflict();
        db.RefundDecisions.Add(new RefundAudit { RefundId = id, AdminId = admin,
            Approved = approved, Reason = body.Reason!.Trim(), CreatedAtUtc = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }
}
