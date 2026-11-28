namespace TicketService.Resilience;

/// <summary>Mencatat perpindahan state circuit breaker (Open, HalfOpen, Closed) agar bisa di-assert dan ditampilkan saat demo.</summary>
public sealed class CircuitStateTracker
{
    private readonly List<string> _transitions = new();
    private readonly object _lock = new();

    public void Record(string state)
    {
        lock (_lock) _transitions.Add(state);
        Console.WriteLine($"[CircuitBreaker] -> {state}");
    }

    public IReadOnlyList<string> Transitions
    {
        get { lock (_lock) return _transitions.ToArray(); }
    }
}
