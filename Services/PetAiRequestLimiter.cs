using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiRequestLimiter
{
    public const int RequestsPerMinute = 3;

    public const int RequestsPerDay = 30;

    public const int MaxConcurrentRequests = 4;

    public const int MaxTrackedUsers = 10000;

    private readonly object _gate = new();

    private readonly Dictionary<int, UserState> _users = new();

    private readonly TimeProvider _clock;

    private int _activeRequests;

    public PetAiRequestLimiter()
        : this(TimeProvider.System)
    {
    }

    public PetAiRequestLimiter(TimeProvider clock)
    {
        _clock = clock ??
            throw new ArgumentNullException(nameof(clock));
    }

    private sealed class UserState
    {
        public Queue<DateTimeOffset> Requests { get; } = new();

        public bool Active { get; set; }
    }

    public IDisposable? TryAcquire(
        int userId,
        out int retryAfterSeconds)
    {
        retryAfterSeconds = 1;

        if (userId <= 0)
            return null;

        lock (_gate)
        {
            var now = _clock.GetUtcNow();

            var cutoff = now.AddDays(-1);

            if (_activeRequests >= MaxConcurrentRequests)
                return null;

            if (!_users.TryGetValue(userId, out var state))
            {
                if (_users.Count >= MaxTrackedUsers)
                {
                    var expired = _users
                        .Where(x =>
                            !x.Value.Active &&
                            (x.Value.Requests.Count == 0 ||
                             x.Value.Requests.Last() <= cutoff))
                        .Select(x => x.Key)
                        .ToArray();

                    foreach (var id in expired)
                        _users.Remove(id);
                }

                if (_users.Count >= MaxTrackedUsers)
                {
                    retryAfterSeconds = 60;
                    return null;
                }

                state = new UserState();

                _users.Add(userId, state);
            }

            while (state.Requests.Count > 0 &&
                   state.Requests.Peek() <= cutoff)
            {
                state.Requests.Dequeue();
            }

            if (state.Active)
                return null;

            if (state.Requests.Count >= RequestsPerDay)
            {
                retryAfterSeconds = Math.Max(
                    1,
                    (int)Math.Ceiling(
                        (state.Requests.Peek().AddDays(1) -
                         now).TotalSeconds));

                return null;
            }

            var minuteCutoff = now.AddMinutes(-1);

            var recent = state.Requests
                .Where(x => x > minuteCutoff)
                .ToArray();

            if (recent.Length >= RequestsPerMinute)
            {
                retryAfterSeconds = Math.Max(
                    1,
                    (int)Math.Ceiling(
                        (recent[0].AddMinutes(1) -
                         now).TotalSeconds));

                return null;
            }

            state.Requests.Enqueue(now);

            state.Active = true;

            _activeRequests++;

            retryAfterSeconds = 0;

            return new RequestLease(this, userId);
        }
    }

    private void Release(int userId)
    {
        lock (_gate)
        {
            if (_users.TryGetValue(userId, out var state) &&
                state.Active)
            {
                state.Active = false;

                _activeRequests--;
            }
        }
    }

    private sealed class RequestLease : IDisposable
    {
        private PetAiRequestLimiter? _owner;

        private readonly int _userId;

        public RequestLease(
            PetAiRequestLimiter owner,
            int userId)
        {
            _owner = owner;

            _userId = userId;
        }

        public void Dispose()
        {
            Interlocked.Exchange(
                ref _owner,
                null)?.Release(_userId);
        }
    }
}
