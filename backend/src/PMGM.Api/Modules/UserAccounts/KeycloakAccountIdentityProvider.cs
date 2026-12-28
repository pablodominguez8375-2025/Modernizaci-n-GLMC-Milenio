using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace PMGM.Api.Modules.UserAccounts;

public sealed class KeycloakAccountIdentityProvider(HttpClient http, IOptions<AccountIdentityOptions> options) : IAccountIdentityProvider, IAccountIdentityInventory, IAccountIdentitySecurityReader, IUniqueMasterIdentityVerifier, IAccountIdentityLifecycleCommands, IAccountIdentityEmailCommands
{
    private readonly AccountIdentityOptions settings = options.Value;
    public string Issuer => settings.Issuer.Trim();
    public bool Configured => Uri.TryCreate(settings.ServerUrl, UriKind.Absolute, out var server) &&
        server.Scheme is "https" or "http" && Uri.TryCreate(Issuer, UriKind.Absolute, out _) &&
        Issuer.Length <= 500 && !string.IsNullOrWhiteSpace(settings.Realm) && !string.IsNullOrWhiteSpace(settings.ClientSecret);
    private string Admin(string path) => $"{settings.ServerUrl.TrimEnd('/')}/admin/realms/{Uri.EscapeDataString(settings.Realm)}/{path}";
    private async Task<string> Token(CancellationToken ct)
    {
        if (!Configured) throw new AccountDeliveryException();
        using var response = await http.PostAsync($"{settings.ServerUrl.TrimEnd('/')}/realms/{Uri.EscapeDataString(settings.Realm)}/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string,string> { ["grant_type"]="client_credentials", ["client_id"]=settings.ClientId, ["client_secret"]=settings.ClientSecret }), ct);
        if (!response.IsSuccessStatusCode) throw new AccountDeliveryException();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return json.RootElement.GetProperty("access_token").GetString() ?? throw new AccountDeliveryException();
    }
    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, Admin(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await Token(ct));
        if (body is not null) request.Content = JsonContent.Create(body);
        return await http.SendAsync(request, ct);
    }
    private static string Attribute(JsonElement user, string name)
        => user.TryGetProperty("attributes",out var a) && a.ValueKind==JsonValueKind.Object && a.TryGetProperty(name,out var v) && v.ValueKind==JsonValueKind.Array && v.GetArrayLength()>0
            ? v.EnumerateArray().FirstOrDefault().GetString() ?? "" : "";
    private static void Success(HttpResponseMessage response)
    {
        if(response.StatusCode==HttpStatusCode.Conflict) throw new AccountConflictException();
        if(!response.IsSuccessStatusCode) throw new AccountDeliveryException();
    }
    public async Task<PreparedIdentity> PrepareDisabledAsync(AccountIdentity account, string temporaryPassword, CancellationToken ct)
    {
        // Fail-closed: el rol global de Máster jamás se concede por esta vía (regla del PO 22-10).
        if(account.PlatformAdministrator) throw new AccountConflictException();
        var loginIdentifier=account.LoginIdentifier;
        string? subject=null; var created=false;
        using(var lookup=await Send(HttpMethod.Get,$"users?username={Uri.EscapeDataString(loginIdentifier)}&exact=true",null,ct))
        {
            Success(lookup);using var json=JsonDocument.Parse(await lookup.Content.ReadAsStringAsync(ct));
            if(json.RootElement.GetArrayLength()>0)
            {
                var existing=json.RootElement[0];
                if(existing.GetProperty("enabled").GetBoolean() || Attribute(existing,"pmgm_managed")!="active-member-accounts" ||
                   Attribute(existing,"pmgm_member_id")!=(account.MemberId?.ToString()??"") ||
                   Attribute(existing,"pmgm_account_kind")!=(account.Superuser?"superuser":"member") ||
                   !string.Equals(existing.GetProperty("email").GetString(),account.Email,StringComparison.OrdinalIgnoreCase)) throw new AccountConflictException();
                subject=existing.GetProperty("id").GetString();
            }
        }
        var parts=account.Name.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var names=parts.Length>1?string.Join(' ',parts[..^1]):account.Name;
        var userRepresentation=new { username=loginIdentifier,email=account.Email,
                firstName=names,lastName=parts.Length>1?parts[^1]:"Plataforma",enabled=false,emailVerified=false,
                requiredActions=new[]{"UPDATE_PASSWORD"}, attributes=new Dictionary<string,string[]> {
                    ["pmgm_managed"]=["active-member-accounts"],["pmgm_account_kind"]=[account.Superuser?"superuser":"member"],
                    ["pmgm_member_id"]=[account.MemberId?.ToString()??""],["pmgm_scope"]=[account.Superuser?"order":"organization"],
                    ["pmgm_org"]=[account.OrganizationId?.ToString()??""] } };
        if(subject is null)
        {
            using var response=await Send(HttpMethod.Post,"users",userRepresentation,ct);
            Success(response);
            subject=response.Headers.Location?.Segments.Last().Trim('/');
            if(string.IsNullOrWhiteSpace(subject) || !Guid.TryParse(subject,out _)) throw new AccountDeliveryException();
            created=true;
        }
        try
        {
            // A retry may follow a change of Taller: refresh server-derived claims while still disabled.
            if(!created)
            {
                using var update=await Send(HttpMethod.Put,$"users/{Uri.EscapeDataString(subject)}",userRepresentation,ct);Success(update);
            }
            using var password=await Send(HttpMethod.Put,$"users/{subject}/reset-password",new { type="password",value=temporaryPassword,temporary=true },ct);Success(password);
            return new(subject,created);
        }
        catch
        {
            if(created) { try { await RemoveAsync(subject,CancellationToken.None); } catch { /* New identity remains disabled. */ } }
            throw;
        }
    }
    public async Task EnableAsync(string subject,CancellationToken ct)
    {
        using var response=await Send(HttpMethod.Put,$"users/{Uri.EscapeDataString(subject)}",new{enabled=true},ct);Success(response);
    }
    public async Task RemoveAsync(string subject,CancellationToken ct)
    {
        // Disable first: an uncertain activation response must never leave an orphan active.
        using var disabled=await Send(HttpMethod.Put,$"users/{Uri.EscapeDataString(subject)}",new{enabled=false},ct);
        if(disabled.StatusCode!=HttpStatusCode.NotFound) Success(disabled);
        using var removed=await Send(HttpMethod.Delete,$"users/{Uri.EscapeDataString(subject)}",null,ct);
        if(removed.StatusCode!=HttpStatusCode.NotFound) Success(removed);
    }
    // Comandos separados de RemoveAsync (compensación del alta), que solo
    // pueden invocarse tras las comprobaciones de la API en un flujo auditado.
    public async Task DisableAndLogoutAsync(string subject,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) throw new AccountConflictException();
        using var disabled=await Send(HttpMethod.Put,$"users/{id}",new {enabled=false},ct);
        Success(disabled);
        using var logout=await Send(HttpMethod.Post,$"users/{id}/logout",null,ct);
        Success(logout);
    }

    public async Task ReactivateAsync(string subject,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) throw new AccountConflictException();
        using var enabled=await Send(HttpMethod.Put,$"users/{id}",new {enabled=true},ct);
        Success(enabled);
    }

    public async Task DeleteDisabledAsync(string subject,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) throw new AccountConflictException();
        using var lookup=await Send(HttpMethod.Get,$"users/{id}",null,ct);
        Success(lookup);
        using var json=JsonDocument.Parse(await lookup.Content.ReadAsStringAsync(ct));
        var root=json.RootElement;
        if(root.ValueKind!=JsonValueKind.Object ||
           !root.TryGetProperty("id",out var match) ||
           match.ValueKind!=JsonValueKind.String ||
           !Guid.TryParse(match.GetString(),out var observed) || observed!=id ||
           !root.TryGetProperty("enabled",out var status) ||
           status.ValueKind!=JsonValueKind.False)
            throw new AccountConflictException();
        using var removed=await Send(HttpMethod.Delete,$"users/{id}",null,ct);
        Success(removed);
    }

    public async Task<IReadOnlyList<AccountUser>> ListAsync(CancellationToken ct)
    {
        if(!Configured) return [];
        var result=new List<AccountUser>();
        for(var first=0;;first+=100)
        {
            using var response=await Send(HttpMethod.Get,$"users?q=pmgm_managed:active-member-accounts&first={first}&max=100",null,ct);Success(response);
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            foreach(var x in json.RootElement.EnumerateArray().Where(x=>Attribute(x,"pmgm_managed")=="active-member-accounts"))
                result.Add(new AccountUser(x.GetProperty("id").GetString()!,
                    $"{Text(x,"firstName")} {Text(x,"lastName")}".Trim(),Text(x,"email"),x.GetProperty("enabled").GetBoolean(),Attribute(x,"pmgm_account_kind")));
            if(json.RootElement.GetArrayLength()<100) return result;
        }
    }
    // Inventario master-only: listar TODAS las identidades existentes, incluidas las
    // provisionadas antes del alta. Las cuentas sin marca verificada se muestran
    // como protegidas, nunca se reclasifican silenciosamente ni se modifican.
    public async Task<IReadOnlyList<AccountInventoryItem>> ListInventoryAsync(CancellationToken ct)
    {
        if(!Configured) throw new AccountDeliveryException();
        var result=new List<AccountInventoryItem>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(var first=0;first<5000;first+=100)
        {
            using var response=await Send(HttpMethod.Get,$"users?first={first}&max=100",null,ct);Success(response);
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if(json.RootElement.ValueKind!=JsonValueKind.Array) throw new AccountDeliveryException();
            foreach(var x in json.RootElement.EnumerateArray())
            {
                if(!x.TryGetProperty("id",out var id) || !Guid.TryParse(id.GetString(),out var guid)
                    || !x.TryGetProperty("username",out var usernameField)
                    || usernameField.ValueKind!=JsonValueKind.String
                    || !x.TryGetProperty("enabled",out var enabledField)
                    || enabledField.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new AccountDeliveryException();
                var subject=guid.ToString();
                if(!seen.Add(subject)) throw new AccountDeliveryException();
                var username=usernameField.GetString()??"";
                if(string.IsNullOrWhiteSpace(username)) throw new AccountDeliveryException();
                var accountKind=Attribute(x,"pmgm_account_kind");
                var managed=Attribute(x,"pmgm_managed")=="active-member-accounts"
                    && (accountKind is "member" or "superuser");
                var protectedAccount=!managed || string.Equals(username,"admin",StringComparison.OrdinalIgnoreCase)
                    || string.Equals(username,"qa.admin",StringComparison.OrdinalIgnoreCase);
                var kind=protectedAccount?"legacy_protected":accountKind;
                result.Add(new AccountInventoryItem(subject,username,
                    $"{Text(x,"firstName")} {Text(x,"lastName")}".Trim(),
                    enabledField.GetBoolean(),kind,managed&&!protectedAccount,
                    protectedAccount,protectedAccount?"provisioned":"managed"));
            }
            if(json.RootElement.GetArrayLength()<100) return result;
        }
        // No declarar inventario completo si el realm excede el límite de lectura.
        throw new AccountDeliveryException();
    }
    // Consulta de evidencia sin mutación: siempre sobre el UUID exacto, jamás
    // sobre el nombre suministrado por el navegador. Los roles en grupos o
    // aplicaciones cliente se tratan como pendientes hasta verificar composites.
    public async Task<AccountIdentitySecuritySnapshot?> ReadSecuritySnapshotAsync(string subject,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) return null;
        var canonical=id.ToString();
        using var userResponse=await Send(HttpMethod.Get,$"users/{canonical}",null,ct);
        if(userResponse.StatusCode==HttpStatusCode.NotFound) return null;
        Success(userResponse);
        using var user=JsonDocument.Parse(await userResponse.Content.ReadAsStringAsync(ct));
        var root=user.RootElement;
        if(root.ValueKind!=JsonValueKind.Object ||
            !root.TryGetProperty("id",out var identityId) || identityId.ValueKind!=JsonValueKind.String ||
            !Guid.TryParse(identityId.GetString(),out var received) || received!=id ||
            !root.TryGetProperty("username",out var name) || name.ValueKind!=JsonValueKind.String ||
            string.IsNullOrWhiteSpace(name.GetString()) ||
            !root.TryGetProperty("enabled",out var enabled) ||
            enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new AccountDeliveryException();
        var username=name.GetString()!;
        var kind=Attribute(root,"pmgm_account_kind");
        var managed=Attribute(root,"pmgm_managed")=="active-member-accounts" &&
            (kind is "member" or "superuser");

        using var realmResponse=await Send(HttpMethod.Get,$"users/{canonical}/role-mappings/realm/composite",null,ct);
        Success(realmResponse);
        using var realm=JsonDocument.Parse(await realmResponse.Content.ReadAsStringAsync(ct));
        if(realm.RootElement.ValueKind!=JsonValueKind.Array) throw new AccountDeliveryException();
        var privileged=string.Equals(username,"admin",StringComparison.OrdinalIgnoreCase);
        foreach(var role in realm.RootElement.EnumerateArray())
        {
            if(role.ValueKind!=JsonValueKind.Object ||
                !role.TryGetProperty("name",out var value) || value.ValueKind!=JsonValueKind.String)
                throw new AccountDeliveryException();
            var roleName=value.GetString()??"";
            if(roleName.Equals("platform_superadmin",StringComparison.OrdinalIgnoreCase) ||
               roleName.Equals("realm-admin",StringComparison.OrdinalIgnoreCase) ||
               roleName.Equals("admin",StringComparison.OrdinalIgnoreCase) ||
               roleName.Equals("manage-users",StringComparison.OrdinalIgnoreCase) ||
               roleName.Equals("manage-realm",StringComparison.OrdinalIgnoreCase) ||
               roleName.Equals("impersonation",StringComparison.OrdinalIgnoreCase) ||
               roleName.StartsWith("manage-",StringComparison.OrdinalIgnoreCase))
                privileged=true;
        }

        using var mappingResponse=await Send(HttpMethod.Get,$"users/{canonical}/role-mappings",null,ct);
        Success(mappingResponse);
        using var mappings=JsonDocument.Parse(await mappingResponse.Content.ReadAsStringAsync(ct));
        if(mappings.RootElement.ValueKind!=JsonValueKind.Object) throw new AccountDeliveryException();
        var clientMappingUnknown=false;
        if(mappings.RootElement.TryGetProperty("clientMappings",out var clients))
        {
            if(clients.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
                throw new AccountDeliveryException();
            clientMappingUnknown=clients.ValueKind==JsonValueKind.Object && clients.EnumerateObject().Any();
        }

        using var groupResponse=await Send(HttpMethod.Get,$"users/{canonical}/groups?first=0&max=1",null,ct);
        Success(groupResponse);
        using var groups=JsonDocument.Parse(await groupResponse.Content.ReadAsStringAsync(ct));
        if(groups.RootElement.ValueKind!=JsonValueKind.Array) throw new AccountDeliveryException();
        var unknownGroupRoles=groups.RootElement.GetArrayLength()>0;
        // Evidencia incompleta implica denegación en la política, no aprobación
        // por ausencia de un nombre de rol en una lista parcial.
        return new AccountIdentitySecuritySnapshot(canonical,username,kind,
            enabled.GetBoolean(),managed,privileged,
            !clientMappingUnknown && !unknownGroupRoles);
    }

    public async Task<bool> VerifyUniqueMasterDistinctFromAsync(
        string actorSubject,string targetSubject,CancellationToken ct)
    {
        // El nombre preferred_username del JWT no prueba por sí solo que su
        // sub sea el mismo que el Máster vivo consultado en Keycloak.
        if(!Guid.TryParse(actorSubject,out var actor) ||
           !Guid.TryParse(targetSubject,out var target) || actor==target)
            return false;
        using var response=await Send(HttpMethod.Get,"users?username=admin&exact=true",null,ct);
        Success(response);
        using var users=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if(users.RootElement.ValueKind!=JsonValueKind.Array ||
           users.RootElement.GetArrayLength()!=1) return false;
        var master=users.RootElement[0];
        if(master.ValueKind!=JsonValueKind.Object ||
           !master.TryGetProperty("id",out var id) || id.ValueKind!=JsonValueKind.String ||
           !Guid.TryParse(id.GetString(),out var masterId) ||
           masterId!=actor || masterId==target ||
           !master.TryGetProperty("username",out var username) ||
           username.ValueKind!=JsonValueKind.String ||
           !string.Equals(username.GetString(),"admin",StringComparison.OrdinalIgnoreCase) ||
           !master.TryGetProperty("enabled",out var enabled) ||
           enabled.ValueKind!=JsonValueKind.True) return false;

        using var rolesResponse=await Send(HttpMethod.Get,
            $"users/{masterId}/role-mappings/realm/composite",null,ct);
        Success(rolesResponse);
        using var roles=JsonDocument.Parse(await rolesResponse.Content.ReadAsStringAsync(ct));
        if(roles.RootElement.ValueKind!=JsonValueKind.Array)
            throw new AccountDeliveryException();
        foreach(var role in roles.RootElement.EnumerateArray())
        {
            if(role.ValueKind!=JsonValueKind.Object ||
                !role.TryGetProperty("name",out var name) || name.ValueKind!=JsonValueKind.String)
                throw new AccountDeliveryException();
            if(string.Equals(name.GetString(),"platform_superadmin",StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public async Task<AccountUser?> FindManagedAsync(string subject,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) return null;
        using var response=await Send(HttpMethod.Get,$"users/{id}",null,ct);
        if(response.StatusCode==HttpStatusCode.NotFound) return null;
        Success(response);
        using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));var x=json.RootElement;
        if(Attribute(x,"pmgm_managed")!="active-member-accounts") return null;
        return new AccountUser(id.ToString(),$"{Text(x,"firstName")} {Text(x,"lastName")}".Trim(),Text(x,"email"),x.GetProperty("enabled").GetBoolean(),Attribute(x,"pmgm_account_kind"));
    }
    public async Task<AccountClaims?> GetClaimsAsync(string subject,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) return null;
        using var response=await Send(HttpMethod.Get,$"users/{id}",null,ct);
        if(response.StatusCode==HttpStatusCode.NotFound) return null;
        Success(response);
        using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));var x=json.RootElement;
        if(Attribute(x,"pmgm_managed")!="active-member-accounts") return null;
        using var rolesResponse=await Send(HttpMethod.Get,$"users/{id}/role-mappings/realm/composite",null,ct);
        Success(rolesResponse);
        using var roles=JsonDocument.Parse(await rolesResponse.Content.ReadAsStringAsync(ct));
        var names=roles.RootElement.EnumerateArray().Select(r=>r.TryGetProperty("name",out var n)?n.GetString():null).OfType<string>().ToArray();
        var scope=Attribute(x,"pmgm_scope");
        var orgs=x.TryGetProperty("attributes",out var a)&&a.TryGetProperty("pmgm_org",out var o)&&o.ValueKind==JsonValueKind.Array
            ?o.EnumerateArray().Select(v=>v.GetString()).OfType<string>().Where(v=>Guid.TryParse(v,out _)).ToArray():[];
        return new AccountClaims(id.ToString(),$"{Text(x,"firstName")} {Text(x,"lastName")}".Trim(),Attribute(x,"pmgm_account_kind"),
            x.GetProperty("enabled").GetBoolean(),names,string.IsNullOrWhiteSpace(scope)?null:scope,orgs);
    }
    public async Task SendPasswordRecoveryEmailAsync(string subject,CancellationToken ct)
    {
        // Enlace de un solo uso con vigencia corta (30 min); el correo lo envía el proveedor, la API nunca ve la clave.
        using var response=await Send(HttpMethod.Put,$"users/{Uri.EscapeDataString(subject)}/execute-actions-email?lifespan=1800",new[]{"UPDATE_PASSWORD"},ct);
        Success(response);
        await LogoutAsync(subject,ct);
    }
    public async Task SetTemporaryPasswordAsync(string subject,string temporaryPassword,CancellationToken ct)
    {
        using var password=await Send(HttpMethod.Put,$"users/{Uri.EscapeDataString(subject)}/reset-password",new{type="password",value=temporaryPassword,temporary=true},ct);
        Success(password);
        await LogoutAsync(subject,ct);
    }
    public async Task<bool> ChangeSuperuserEmailAsync(string subject,string newEmail,CancellationToken ct)
    {
        if(!Guid.TryParse(subject,out var id)) throw new AccountConflictException();
        // Solo cuentas Superusuario gestionadas por la plataforma; nunca el Máster ni cuentas de Hermanos.
        using(var current=await Send(HttpMethod.Get,$"users/{id}",null,ct))
        {
            if(current.StatusCode==HttpStatusCode.NotFound) throw new AccountConflictException();
            Success(current);
            using var json=JsonDocument.Parse(await current.Content.ReadAsStringAsync(ct));
            if(Attribute(json.RootElement,"pmgm_managed")!="active-member-accounts" || Attribute(json.RootElement,"pmgm_account_kind")!="superuser")
                throw new AccountConflictException();
        }
        var normalized=newEmail.Trim().ToLowerInvariant();
        // Se devuelve la representación COMPLETA con los tres campos cambiados: con el perfil de usuario declarativo de Keycloak,
        // un PUT parcial puede rechazarse por atributos obligatorios (nombre/apellido). En el Superusuario el nombre de ingreso es el correo.
        System.Text.Json.Nodes.JsonObject representation;
        using(var current=await Send(HttpMethod.Get,$"users/{id}",null,ct))
        {
            Success(current);
            representation=System.Text.Json.Nodes.JsonNode.Parse(await current.Content.ReadAsStringAsync(ct)) as System.Text.Json.Nodes.JsonObject ?? throw new AccountDeliveryException{Detail="keycloak_user_unreadable"};
        }
        var originalUsername=representation["username"]?.GetValue<string>();
        // Si el realm no permite editar el nombre de ingreso (atributo de solo lectura), se cambia solo el correo y el nombre de ingreso
        // anterior se conserva: Keycloak permite ingresar con el correo cuando "ingreso con correo" está activo.
        var loginNameChanged=true;
        foreach(var changeUsername in new[]{true,false})
        {
            if(changeUsername) representation["username"]=normalized; else representation["username"]=originalUsername;
            representation["email"]=normalized;
            representation["emailVerified"]=false;
            using var update=await Send(HttpMethod.Put,$"users/{id}",representation,ct);
            if(update.StatusCode==HttpStatusCode.Conflict) throw new AccountConflictException();
            if(update.IsSuccessStatusCode) break;
            // Solo el código y el mensaje técnico de Keycloak (p. ej. error-user-attribute-required); nunca datos personales.
            var reason="";
            try { using var doc=JsonDocument.Parse(await update.Content.ReadAsStringAsync(ct)); reason=doc.RootElement.TryGetProperty("errorMessage",out var m)?m.GetString()??"":""; } catch(JsonException) { }
            if(changeUsername && originalUsername is not null && (int)update.StatusCode==400 && reason=="error-user-attribute-read-only") { loginNameChanged=false; continue; }
            throw new AccountDeliveryException{Detail=$"keycloak_{(int)update.StatusCode}"+(reason.Length is > 0 and <= 80 && reason.All(c=>char.IsLetterOrDigit(c)||c is '-' or '_' or '.' or ' ')?":"+reason:"")};
        }
        await LogoutAsync(subject,ct);
        return loginNameChanged;
    }
    public async Task<MasterEmailChangeResult?> ChangeMasterEmailAsync(string actorSubject,string newEmail,CancellationToken ct)
    {
        if(!Guid.TryParse(actorSubject,out var id)) return null;
        System.Text.Json.Nodes.JsonObject representation;
        using(var current=await Send(HttpMethod.Get,$"users/{id}",null,ct))
        {
            if(current.StatusCode==HttpStatusCode.NotFound) return null;
            Success(current);
            representation=System.Text.Json.Nodes.JsonNode.Parse(await current.Content.ReadAsStringAsync(ct)) as System.Text.Json.Nodes.JsonObject ?? throw new AccountDeliveryException{Detail="keycloak_user_unreadable"};
        }
        // Solo el Máster vivo: mismo id que el solicitante, habilitado y con el rol platform_superadmin en Keycloak.
        if(!Guid.TryParse(representation["id"]?.GetValue<string>(),out var observed) || observed!=id ||
           representation["enabled"]?.GetValue<bool>()!=true) return null;
        using(var rolesResponse=await Send(HttpMethod.Get,$"users/{id}/role-mappings/realm/composite",null,ct))
        {
            Success(rolesResponse);
            using var roles=JsonDocument.Parse(await rolesResponse.Content.ReadAsStringAsync(ct));
            if(roles.RootElement.ValueKind!=JsonValueKind.Array) throw new AccountDeliveryException();
            var isMaster=roles.RootElement.EnumerateArray().Any(r=>r.ValueKind==JsonValueKind.Object &&
                r.TryGetProperty("name",out var n) && n.ValueKind==JsonValueKind.String &&
                string.Equals(n.GetString(),"platform_superadmin",StringComparison.OrdinalIgnoreCase));
            if(!isMaster) return null;
        }
        var normalized=newEmail.Trim().ToLowerInvariant();
        var previous=representation["email"]?.GetValue<string>()??"";
        if(string.Equals(previous,normalized,StringComparison.OrdinalIgnoreCase)) return new MasterEmailChangeResult(previous,true);
        // Un correo no puede estar en uso por otra cuenta aunque el realm admita duplicados.
        using(var inUse=await Send(HttpMethod.Get,$"users?email={Uri.EscapeDataString(normalized)}&exact=true",null,ct))
        {
            Success(inUse);
            using var found=JsonDocument.Parse(await inUse.Content.ReadAsStringAsync(ct));
            if(found.RootElement.ValueKind!=JsonValueKind.Array) throw new AccountDeliveryException();
            if(found.RootElement.EnumerateArray().Any(u=>!(u.TryGetProperty("id",out var other) && Guid.TryParse(other.GetString(),out var otherId) && otherId==id)))
                throw new AccountConflictException();
        }
        // Se devuelve la representación completa (perfil de usuario declarativo de Keycloak); el usuario de ingreso
        // («admin») y el id NO se tocan: InitialLoad__MasterSubject y el rol platform_superadmin siguen válidos.
        representation["email"]=normalized;
        using var update=await Send(HttpMethod.Put,$"users/{id}",representation,ct);
        if(update.StatusCode==HttpStatusCode.Conflict) throw new AccountConflictException();
        if(!update.IsSuccessStatusCode)
        {
            var reason="";
            try { using var doc=JsonDocument.Parse(await update.Content.ReadAsStringAsync(ct)); reason=doc.RootElement.TryGetProperty("errorMessage",out var m)?m.GetString()??"":""; } catch(JsonException) { }
            throw new AccountDeliveryException{Detail=$"keycloak_{(int)update.StatusCode}"+(reason.Length is > 0 and <= 80 && reason.All(c=>char.IsLetterOrDigit(c)||c is '-' or '_' or '.' or ' ')?":"+reason:"")};
        }
        // El correo ya cambió: un fallo al cerrar sesiones no debe reportarse como error del cambio.
        try { await LogoutAsync(actorSubject,ct); } catch(Exception e) when(e is AccountDeliveryException or HttpRequestException or TaskCanceledException) { }
        return new MasterEmailChangeResult(previous,false);
    }
    private async Task LogoutAsync(string subject,CancellationToken ct)
    {
        using var response=await Send(HttpMethod.Post,$"users/{Uri.EscapeDataString(subject)}/logout",null,ct);
        if(response.StatusCode!=HttpStatusCode.NotFound) Success(response);
    }
    private static string Text(JsonElement user,string field)=>user.TryGetProperty(field,out var value)?value.GetString()??"":"";
}
