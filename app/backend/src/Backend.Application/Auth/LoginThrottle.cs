namespace Backend.Application.Auth;

// PDR-082 (A05): chống thử đăng nhập hàng loạt kể cả với email không tồn tại.
// Ngưỡng: tối đa 5 lần thất bại / 15 phút theo email và 20 lần thất bại / 15 phút theo IP nguồn.
public interface ILoginThrottle
{
    bool IsBlocked(string normalizedEmail, string sourceIp, DateTime utcNow);
    bool TryRecordFailure(string normalizedEmail, string sourceIp, DateTime utcNow);
    void ResetEmail(string normalizedEmail);
}

public sealed class InMemoryLoginThrottle : ILoginThrottle
{
    public const int MaxFailuresPerEmail = 5;
    public const int MaxFailuresPerIp = 20;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    // shortcut: state is process-local and resets on restart, use shared storage before running multiple instances.
    private readonly object _gate = new();
    private readonly Dictionary<string, Queue<DateTime>> _emailFailures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Queue<DateTime>> _ipFailures = new(StringComparer.Ordinal);

    public bool IsBlocked(string normalizedEmail, string sourceIp, DateTime utcNow)
    {
        lock (_gate)
            return CountRecent(_emailFailures, normalizedEmail, utcNow) >= MaxFailuresPerEmail
                || CountRecent(_ipFailures, NormalizeSource(sourceIp), utcNow) >= MaxFailuresPerIp;
    }

    public bool TryRecordFailure(string normalizedEmail, string sourceIp, DateTime utcNow)
    {
        lock (_gate)
        {
            if (IsBlocked(normalizedEmail, sourceIp, utcNow)) return false;
            AddAttempt(_emailFailures, normalizedEmail, utcNow);
            AddAttempt(_ipFailures, NormalizeSource(sourceIp), utcNow);
            return true;
        }
    }

    public void ResetEmail(string normalizedEmail)
    {
        lock (_gate) _emailFailures.Remove(normalizedEmail);
    }

    private static string NormalizeSource(string sourceIp) =>
        string.IsNullOrWhiteSpace(sourceIp) ? "unknown" : sourceIp.Trim();

    private static int CountRecent(Dictionary<string, Queue<DateTime>> store, string key, DateTime utcNow)
    {
        if (!store.TryGetValue(key, out var queue)) return 0;
        var cutoff = utcNow - Window;
        Prune(queue, cutoff);
        return queue.Count;
    }

    private static void AddAttempt(Dictionary<string, Queue<DateTime>> store, string key, DateTime utcNow)
    {
        if (!store.TryGetValue(key, out var queue)) store[key] = queue = new Queue<DateTime>();
        var cutoff = utcNow - Window;
        Prune(queue, cutoff);
        queue.Enqueue(utcNow);
    }

    private static void Prune(Queue<DateTime> queue, DateTime cutoff)
    {
        while (queue.Count > 0 && queue.Peek() <= cutoff)
            queue.Dequeue();
    }
}
