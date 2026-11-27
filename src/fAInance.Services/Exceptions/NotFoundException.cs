namespace fAInance.Services.Exceptions;

/// <summary>Thrown when a requested entity does not exist.</summary>
public class NotFoundException(string entityName, string id)
    : Exception($"{entityName} with id '{id}' was not found.")
{
    public string EntityName { get; } = entityName;
    public string EntityId { get; } = id;
}
