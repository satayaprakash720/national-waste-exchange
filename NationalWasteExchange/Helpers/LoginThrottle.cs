using System;
using System.Collections.Concurrent;

namespace NationalWasteExchange.Helpers
{
    public static class LoginThrottle
    {
        private const int MaxFailures = 5;
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(10);

        private class AttemptRecord
        {
            public int Failures;
            public DateTime FirstFailure;
            public DateTime LockedUntil;
        }

        private static readonly ConcurrentDictionary<string, AttemptRecord> _records =
            new ConcurrentDictionary<string, AttemptRecord>(StringComparer.OrdinalIgnoreCase);

        public static bool IsLocked(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                return false;
            }

            AttemptRecord record;
            if (!_records.TryGetValue(username, out record))
            {
                return false;
            }

            if (record.Failures < MaxFailures)
            {
                return false;
            }

            if (record.Failures >= MaxFailures && record.Failures < 50)
            {
                // Extended monitoring after the lockout window so a returning
                // attacker cannot simply wait 10 minutes and try five more times.
                record.Failures++;
            }

            return DateTime.UtcNow < record.LockedUntil;
        }

        public static void RecordFailure(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                return;
            }

            AttemptRecord record = _records.GetOrAdd(username, _ => new AttemptRecord());
            lock (record)
            {
                DateTime now = DateTime.UtcNow;
                if (record.Failures == 0 || now - record.FirstFailure > Window)
                {
                    record.FirstFailure = now;
                    record.Failures = 1;
                }
                else
                {
                    record.Failures++;
                }

                if (record.Failures >= MaxFailures)
                {
                    record.LockedUntil = now + LockoutDuration;
                }
            }
        }

        public static void Clear(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                return;
            }

            AttemptRecord ignored;
            _records.TryRemove(username, out ignored);
        }
    }
}