using System.Net;

namespace tesis.Backend.Common.Exceptions;

/// <summary>Se lanza cuando un recurso solicitado no existe.</summary>
public sealed class NotFoundException(string message) : AppException(message, HttpStatusCode.NotFound);

/// <summary>Se lanza cuando una operación no puede ejecutarse por reglas de negocio.</summary>
public sealed class BusinessRuleException(string message) : AppException(message, HttpStatusCode.UnprocessableEntity);

/// <summary>Se lanza cuando los datos de entrada no cumplen una validación (formato, dominio permitido, política de contraseña, etc.).</summary>
public sealed class ValidationAppException(string message) : AppException(message, HttpStatusCode.BadRequest);

/// <summary>
/// Se lanza cuando la autenticación falla (credenciales inválidas, cuenta inactiva/bloqueada, token inválido).
/// El mensaje debe ser siempre genérico para no revelar si el correo existe o no (evita enumeración de usuarios).
/// </summary>
public sealed class UnauthorizedAppException(string message) : AppException(message, HttpStatusCode.Unauthorized);

/// <summary>Se lanza cuando un recurso ya existe y no puede duplicarse (ej. correo ya registrado).</summary>
public sealed class ConflictAppException(string message) : AppException(message, HttpStatusCode.Conflict);
