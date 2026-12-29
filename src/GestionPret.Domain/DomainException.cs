namespace GestionPret.Domain;

public enum DomainError
{
    /// <summary>The actor is not allowed to do this (role, ownership or separation of duties).</summary>
    Forbidden,
    /// <summary>The action does not exist from the current state.</summary>
    InvalidTransition,
    /// <summary>The action is allowed but the data breaks a business rule.</summary>
    BusinessRule,
}

/// <summary>Messages are shown to end users, so they are written in French.</summary>
public sealed class DomainException(DomainError error, string message) : Exception(message)
{
    public DomainError Error { get; } = error;
}
