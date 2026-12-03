namespace BuildingBlocks.Domain.Exceptions;

public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }
}

public class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message) { }
}

public class AlreadyExistsException : DomainException
{
    public AlreadyExistsException(string message) : base(message) { }
}

public class ValidationException : DomainException
{
    public IDictionary<string, string[]> Errors { get; }

    public ValidationException(string message) : base(message)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationException(IDictionary<string, string[]> errors, string message = "Bir veya daha fazla doğrulama hatası oluştu.") : base(message)
    {
        Errors = errors;
    }
}
