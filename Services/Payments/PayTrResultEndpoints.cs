using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrResultEndpoints
{
    public static void MapPayTrResultEndpoints(
        this IEndpointRouteBuilder app)
    {
        app.MapGet(
            "/payments/result/success",
            (HttpContext http) => CreatePage(
                http,
                "Ödeme durumunu kontrol edin",
                "Kesin ödeme sonucunu uygulamadan kontrol ediniz."))
            .AllowAnonymous();

        app.MapGet(
            "/payments/result/failure",
            (HttpContext http) => CreatePage(
                http,
                "Ödeme durumunu kontrol edin",
                "Uygulamaya dönerek sipariş durumunuzu kontrol ediniz."))
            .AllowAnonymous();
    }

    private static IResult CreatePage(
        HttpContext http,
        string title,
        string message)
    {
        http.Response.Headers["Cache-Control"] =
            "no-store, no-cache, max-age=0";

        http.Response.Headers["Pragma"] = "no-cache";

        http.Response.Headers["X-Content-Type-Options"] =
            "nosniff";

        http.Response.Headers["Referrer-Policy"] =
            "no-referrer";

        http.Response.Headers["Content-Security-Policy"] =
            "default-src 'none'; " +
            "style-src 'unsafe-inline'; " +
            "base-uri 'none'; " +
            "form-action 'none'; " +
            "frame-ancestors 'none'";

        var safeTitle =
            System.Net.WebUtility.HtmlEncode(title);

        var safeMessage =
            System.Net.WebUtility.HtmlEncode(message);

        var html = $$"""
        <!doctype html>
        <html lang="tr">
        <head>
        <meta charset="utf-8">
        <meta name="viewport"
            content="width=device-width,initial-scale=1">
        <title>{{safeTitle}}</title>
        <style>
        body {
            font-family: system-ui, sans-serif;
            background: #f5f7f6;
            color: #20352b;
            margin: 0;
            padding: 24px;
        }
        main {
            max-width: 480px;
            margin: 12vh auto;
            padding: 32px;
            background: white;
            border-radius: 16px;
            text-align: center;
        }
        p { line-height: 1.6; }
        </style>
        </head>
        <body>
        <main>
            <h2>LoyalAnimal</h2>
            <h1>{{safeTitle}}</h1>
            <p>{{safeMessage}}</p>
            <p>Bu ekran ödeme onayı değildir.</p>
        </main>
        </body>
        </html>
        """;

        return Results.Content(
            html, "text/html; charset=utf-8");
    }
}
