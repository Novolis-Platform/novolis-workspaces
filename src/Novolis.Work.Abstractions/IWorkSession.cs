namespace Novolis.Work;

/// <summary>
/// Opaque authenticated session for a work store. Implementations must not expose provider tokens on this interface.
/// </summary>
public interface IWorkSession : IAsyncDisposable
{
    /// <summary>Whether the session is authenticated.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Display name for the signed-in principal, when known.</summary>
    string? DisplayName { get; }
}
