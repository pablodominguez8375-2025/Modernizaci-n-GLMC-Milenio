using System.Net.Mail;
using System.Security.Cryptography;

namespace PMGM.Api.Modules.UserAccounts;

public sealed record CreateUserAccountRequest(Guid? MemberId, Guid? OrganizationId,
    bool PlatformAdministrator = false, string? PlatformName = null, string? PlatformEmail = null,
    bool Superuser = false);
public sealed record AccountCandidate(Guid MemberId, Guid OrganizationId, string Name, string Email, string Rut, string Workshop);
/// <summary>
/// <c>PlatformAdministrator</c> (rol global Máster) NUNCA se concede desde el alta
/// común: existe una sola cuenta Máster, provista fuera de esta API. El superusuario
/// es otra cosa: cuenta de soporte sin rol global, con perfiles limitados.
/// </summary>
public sealed record AccountIdentity(string Name, string Email, Guid? MemberId, Guid? OrganizationId, bool PlatformAdministrator,
    bool Superuser = false, string? LoginIdentifierOverride = null)
{
    // RUT is a login identifier only; database and OIDC subjects remain opaque technical IDs.
    public string LoginIdentifier => LoginIdentifierOverride ?? Email.ToLowerInvariant();
}
public sealed record PreparedIdentity(string Subject, bool Created);
/// <summary>Identidad efectiva de una cuenta gestionada, tal como la verá el token: roles, alcance y Talleres.</summary>
public sealed record AccountClaims(string Subject, string Name, string Kind, bool Enabled, string[] Roles, string? Scope, string[] Organizations);
public sealed record AccountUser(string Subject, string Name, string Email, bool Enabled, string Kind);

// Inventario de solo lectura de Keycloak, separado de la lista de cuentas gestionadas.
// Nunca concede automáticamente derecho a activar/desactivar/borrar una cuenta heredada.
public sealed record AccountInventoryItem(string Subject, string Username, string Name, bool Enabled,
    string Kind, bool Managed, bool Protected, string Origin);

public interface IAccountIdentityInventory
{
    Task<IReadOnlyList<AccountInventoryItem>> ListInventoryAsync(CancellationToken ct);
}

// Evidencia de seguridad en vivo, independiente del inventario visual. Los
// permisos privilegiados no se infieren de un atributo pmgm_managed ni del UI.
public sealed record AccountIdentitySecuritySnapshot(
    string Subject, string Username, string Kind, bool Enabled, bool Managed,
    bool PrivilegedRoleDetected, bool EffectiveRoleEvidenceComplete);

public interface IAccountIdentitySecurityReader
{
    Task<AccountIdentitySecuritySnapshot?> ReadSecuritySnapshotAsync(string subject, CancellationToken ct);
}

// Una excepción de borrado de una cuenta heredada exige comprobar
// el Master real por separado, con rol efectivo en Keycloak.
public interface IUniqueMasterIdentityVerifier
{
    Task<bool> VerifyUniqueMasterDistinctFromAsync(string actorSubject, string targetSubject, CancellationToken ct);
}

public sealed record AccountLifecycleMutationRequest(string? Reason, string? Confirmation);

public interface IAccountIdentityLifecycleCommands
{
    Task DisableAndLogoutAsync(string subject, CancellationToken ct);
    Task ReactivateAsync(string subject, CancellationToken ct);
    Task DeleteDisabledAsync(string subject, CancellationToken ct);
}

/// <summary>El Máster corrige el correo de un Superusuario (su nombre de ingreso es ese correo).</summary>
public interface IAccountIdentityEmailCommands
{
    /// <returns>true si también cambió el nombre de ingreso; false si Keycloak lo tiene de solo lectura y se conservó el anterior.</returns>
    Task<bool> ChangeSuperuserEmailAsync(string subject, string newEmail, CancellationToken ct);

    /// <summary>
    /// El Máster pone o cambia SU PROPIO correo (#1306). Conserva el usuario de ingreso y el id de Keycloak.
    /// Devuelve null si la cuenta no es el Máster vivo y habilitado de la plataforma.
    /// </summary>
    Task<MasterEmailChangeResult?> ChangeMasterEmailAsync(string actorSubject, string newEmail, CancellationToken ct);
}
/// <param name="Previous">Correo anterior (puede ser el de relleno del instalador).</param>
/// <param name="Unchanged">true si el correo nuevo ya era el actual: no se modificó nada.</param>
public sealed record MasterEmailChangeResult(string Previous, bool Unchanged);
public sealed record UpdatePlatformAccountRequest(string? DisplayName, string? MobilePhone);
public sealed record ChangeAccountEmailRequest(string? Email, string? Reason);

public interface IAccountIdentityProvider
{
    bool Configured { get; }
    string Issuer { get; }
    Task<PreparedIdentity> PrepareDisabledAsync(AccountIdentity account, string temporaryPassword, CancellationToken ct);
    Task EnableAsync(string subject, CancellationToken ct);
    Task RemoveAsync(string subject, CancellationToken ct);
    Task<IReadOnlyList<AccountUser>> ListAsync(CancellationToken ct);
    /// <summary>Cuenta gestionada por la plataforma o null si no existe / no es gestionada.</summary>
    Task<AccountUser?> FindManagedAsync(string subject, CancellationToken ct);
    /// <summary>Roles efectivos, alcance y Talleres de una cuenta gestionada (para «Ver como»); null si no existe o no es gestionada.</summary>
    Task<AccountClaims?> GetClaimsAsync(string subject, CancellationToken ct);
    /// <summary>Modalidad A: el proveedor envía un enlace de un solo uso (UPDATE_PASSWORD) al correo de la cuenta.</summary>
    Task SendPasswordRecoveryEmailAsync(string subject, CancellationToken ct);
    /// <summary>Modalidad B: clave temporal con cambio obligatorio; cierra las sesiones activas.</summary>
    Task SetTemporaryPasswordAsync(string subject, string temporaryPassword, CancellationToken ct);
}
public sealed record PasswordRecoveryRequest(string? Modality, string? Reason);
public interface IInitialAccountMail
{
    bool Configured { get; }
    Task SendAsync(AccountIdentity account, string temporaryPassword, CancellationToken ct);
}
public sealed class AccountDeliveryException : Exception { public string? Detail { get; init; } }
public sealed class AccountConflictException : Exception { }

public static class AccountPassword
{
    public static string Generate()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%";
        var characters = new char[24];
        characters[0] = 'A'; characters[1] = 'a'; characters[2] = '7'; characters[3] = '!';
        for (var i = 4; i < characters.Length; i++) characters[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        RandomNumberGenerator.Shuffle(characters.AsSpan());
        return new string(characters);
    }
    public static bool ValidEmail(string? value)
        => value is { Length: > 0 and <= 320 } && value == value.Trim() &&
           MailAddress.TryCreate(value, out var mail) && mail.Address == value && value.Contains('@');
}

public sealed class AccountIdentityOptions
{
    public string ServerUrl { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Realm { get; set; } = "pmgm";
    public string ClientId { get; set; } = "pmgm-account-admin";
    public string ClientSecret { get; set; } = "";
    // Por defecto no cambia la autenticación existente. Se activa solo tras UAT
    // del servicio de introspección para garantizar revocación efectiva.
    public bool RequireLiveTokenIntrospection { get; set; } = false;
    // Gate de activación de endpoints. NO habilitar hasta UAT de introspección y
    // pruebas de coordinación DB/Keycloak aprobadas para el entorno destino.
    public bool EnableLifecycleMutations { get; set; } = false;
}
public sealed class InitialAccountMailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
    public string LoginUrl { get; set; } = "";
}
