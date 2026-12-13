namespace Backend.Application.Auth;

// PDR-082 (A05): giữ chỗ cho lượt thử trước khi kiểm mật khẩu, kể cả email không tồn tại.
public interface ILoginThrottle
{
    bool TryBeginAttempt(string normalizedEmail, string sourceIp, DateTime utcNow, out long attemptId);
    void CompleteAttempt(long attemptId, bool? succeeded);
}

public sealed class InMemoryLoginThrottle : ILoginThrottle
{
    public const int MaxFailuresPerEmail = 5;
    public const int MaxFailuresPerIp = 20;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    // shortcut: state is process-local and resets on restart, use shared storage before running multiple instances.
    private sealed class Attempt(DateTime at, string email, string ip)
    {
        public DateTime At { get; } = at;
        public string Email { get; } = email;
        public string Ip { get; } = ip;
        public bool Completed { get; set; }
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, List<Attempt>> _emailFailures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Attempt>> _ipFailures = new(StringComparer.Ordinal);
    private readonly Dictionary<long, Attempt> _active = new();
    private long _nextId;
    private int _requests;

    public bool TryBeginAttempt(string normalizedEmail, string sourceIp, DateTime utcNow, out long attemptId)
    {
        lock (_gate)
        {
            if (++_requests % 64 == 0) Sweep(utcNow);
            var ip = string.IsNullOrWhiteSpace(sourceIp) ? "unknown" : sourceIp.Trim();
            Prune(_emailFailures, normalizedEmail, utcNow);
            Prune(_ipFailures, ip, utcNow);
            if (Count(_emailFailures, normalizedEmail) >= MaxFailuresPerEmail || Count(_ipFailures, ip) >= MaxFailuresPerIp)
            {
                attemptId = 0;
                return false;
            }

            attemptId = ++_nextId;
            var attempt = new Attempt(utcNow, normalizedEmail, ip);
            Add(_emailFailures, normalizedEmail, attempt);
            Add(_ipFailures, ip, attempt);
            _active.Add(attemptId, attempt);
            return true;
        }
    }

    public void CompleteAttempt(long attemptId, bool? succeeded)
    {
        lock (_gate)
        {
            if (!_active.Remove(attemptId, out var attempt)) return;
            if (succeeded == false)
            {
                attempt.Completed = true;
                return;
            }

            Remove(_ipFailures, attempt.Ip, attempt);
            Remove(_emailFailures, attempt.Email, attempt);
            if (succeeded == true && _emailFailures.TryGetValue(attempt.Email, out var emailAttempts))
            {
                emailAttempts.RemoveAll(a => a.Completed);
                if (emailAttempts.Count == 0) _emailFailures.Remove(attempt.Email);
            }
        }
    }

    private static int Count(Dictionary<string, List<Attempt>> store, string key) =>
        store.TryGetValue(key, out var attempts) ? attempts.Count : 0;

    private static void Add(Dictionary<string, List<Attempt>> store, string key, Attempt attempt)
    {
        if (!store.TryGetValue(key, out var attempts)) store[key] = attempts = [];
        attempts.Add(attempt);
    }

    private static void Remove(Dictionary<string, List<Attempt>> store, string key, Attempt attempt)
    {
        if (!store.TryGetValue(key, out var attempts)) return;
        attempts.Remove(attempt);
        if (attempts.Count == 0) store.Remove(key);
    }

    private static void Prune(Dictionary<string, List<Attempt>> store, string key, DateTime now)
    {
        if (!store.TryGetValue(key, out var attempts)) return;
        attempts.RemoveAll(a => a.Completed && a.At <= now - Window);
        if (attempts.Count == 0) store.Remove(key);
    }

    private void Sweep(DateTime now)
    {
        foreach (var key in _emailFailures.Keys.ToArray()) Prune(_emailFailures, key, now);
        foreach (var key in _ipFailures.Keys.ToArray()) Prune(_ipFailures, key, now);
    }
}
