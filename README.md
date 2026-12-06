# Conciliación de facturas: sistema legado vs. ERP

Aplicación web que concilia facturas y notas de crédito emitidas en un sistema legado contra su contabilización en ERP en la nube, detecta inconsistencias y clasifica los errores de integración con un modelo de aprendizaje supervisado.

## Componentes

| Carpeta | Contenido |
|---|---|
| `backend/` | API en .NET 10 (arquitectura por capas: Domain, Application, Infrastructure, Api), EF Core, autenticación JWT con roles y ML.NET |
| `backend/tools/ErrorClassifierTrainer` | Herramienta de consola para entrenar y comparar clasificadores |
| `frontend/` | Interfaz en Angular 21 (componentes standalone y signals) |
| `docs/ml` | Plantilla y muestra sintética del formato de entrenamiento |

## Funcionamiento

- **Conciliación**: la llave es sistema legado + unidad de negocio + número de documento. Las notas de crédito se comparan por valor absoluto con tolerancia de 0,01.
- **Roles**: `Administrador` (gestión de usuarios y derivación), `Usuario` (operación y derivación) y `Auditor` (consulta de la bitácora).
- **Fuentes de datos**: cada fuente (STG, legado, ERP) tiene una implementación simulada y una real, que se elige con `UseRealSource` en la configuración. Por defecto todas usan datos simulados, así que la aplicación arranca sin conectarse a ningún sistema externo.
- **Clasificador de errores**: ML.NET (SDCA Maxent) con umbral de confianza 0,7. Está desactivado por defecto (`MachineLearning:Enabled`); para usarlo hay que entrenar un modelo con la herramienta `ErrorClassifierTrainer` y colocarlo en `backend/App_Data/MachineLearning/ErrorClassifier/`.

## Requisitos

- .NET SDK 10
- Node.js 20.19 o superior y npm
- SQL Server Express (o ajustar la cadena `AppDb`)

## Configuración

Los secretos no se guardan en el repositorio. Se definen con `user-secrets`:

```bash
cd backend
dotnet user-secrets set "Auth:JwtSigningKey" "<clave de al menos 32 caracteres>"
dotnet user-secrets set "Auth:EmailEncryptionKey" "<clave base64 de 32 bytes>"
dotnet user-secrets set "Auth:EmailHashKey" "<clave base64 de 32 bytes>"
dotnet user-secrets set "Auth:BootstrapAdminEmail" "admin@example.com"
```

Para conectar fuentes reales, ponga `UseRealSource` en `true` y defina:

```bash
dotnet user-secrets set "ConnectionStrings:Stg" "<cadena de conexión>"
dotnet user-secrets set "Erp:BaseUrl" "<url>"
dotnet user-secrets set "Erp:Username" "<usuario>"
dotnet user-secrets set "Erp:Password" "<contraseña>"
dotnet user-secrets set "Erp:SoapNamespace" "<espacio de nombres SOAP del servicio de reportes>"
```

## Ejecución

```bash
# API (http://localhost:5080)
cd backend
dotnet run --launch-profile http

# Interfaz (http://localhost:4200)
cd frontend
npm install
npm start
```

La primera vez, la API crea la base y el usuario administrador inicial; su contraseña temporal se muestra en el registro de arranque y debe cambiarse al primer ingreso.
