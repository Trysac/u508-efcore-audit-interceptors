namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Base error of this library, with a stable machine-readable <see cref="Code"/>.</summary>
public class AuditException : Exception
{
    /// <summary>The code used when none is given.</summary>
    public const string DefaultCode = "audit_error";

    /// <summary>Initializes a new instance of the <see cref="AuditException"/> class.</summary>
    public AuditException()
        : base("An audit error occurred.")
    {
        Code = DefaultCode;
    }

    /// <summary>Initializes a new instance of the <see cref="AuditException"/> class.</summary>
    /// <param name="message">The message.</param>
    public AuditException(string message)
        : base(message)
    {
        Code = DefaultCode;
    }

    /// <summary>Initializes a new instance of the <see cref="AuditException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public AuditException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = DefaultCode;
    }

    /// <summary>Initializes a new instance of the <see cref="AuditException"/> class.</summary>
    /// <param name="code">The stable machine-readable code.</param>
    /// <param name="message">The message.</param>
    public AuditException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>Gets the stable machine-readable code of the error.</summary>
    public string Code { get; }
}
