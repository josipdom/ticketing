namespace Catalog.Api.Domain;

public sealed class CatalogRuleException(string message) : Exception(message);

public sealed class NotFoundException(string message) : Exception(message);
