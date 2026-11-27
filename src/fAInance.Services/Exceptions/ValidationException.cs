namespace fAInance.Services.Exceptions;

/// <summary>Thrown when input breaks a business rule. Carries one or more user-facing messages.</summary>
public class ValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public ValidationException(params string[] errors)
        : base(string.Join(" ", errors))
    {
        Errors = errors;
    }

    public ValidationException(IEnumerable<string> errors) : this(errors.ToArray())
    {
    }
}
