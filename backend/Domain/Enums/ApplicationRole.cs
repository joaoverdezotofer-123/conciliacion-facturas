namespace tesis.Backend.Domain.Enums;

/// <summary>
/// Roles de aplicación del piloto (Fase 1.2, autenticación local con control de acceso por rol).
/// Jerarquía de responsabilidades: <c>Administrador</c> gestiona qué usuarios pueden ingresar
/// (alta, rol, activar/desactivar, restablecer contraseña); <c>Usuario</c> opera el módulo de
/// facturas (búsqueda, conciliación, diagnóstico, reprocesamiento individual y masivo);
/// <c>Auditor</c> tiene acceso de solo lectura (búsqueda, detalle, conciliación, exportación y
/// bitácora de auditoría), sin poder ejecutar reprocesamientos ni administrar usuarios.
/// </summary>
public enum ApplicationRole
{
    Auditor,
    Usuario,
    Administrador
}
