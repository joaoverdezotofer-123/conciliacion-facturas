using System.Net;

namespace tesis.Backend.Common.Exceptions;

/// <summary>Excepción base de la aplicación, siempre asociada a un código HTTP.</summary>
public abstract class AppException : Exception
{
    public HttpStatusCode StatusCode { get; }

    protected AppException(string message, HttpStatusCode statusCode) : base(message)
    {
        StatusCode = statusCode;
    }
}
