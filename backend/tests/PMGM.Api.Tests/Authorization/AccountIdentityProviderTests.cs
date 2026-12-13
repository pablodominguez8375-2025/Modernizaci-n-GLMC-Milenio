using Xunit;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PMGM.Api.Modules.UserAccounts;

namespace PMGM.Api.Tests.Authorization;

public sealed class AccountIdentityProviderTests
{
    [Fact]
    public void Passwords_are_random_long_and_have_required_character_classes()
    {
        var passwords=Enumerable.Range(0,100).Select(_=>AccountPassword.Generate()).ToArray();
        Assert.Equal(100,passwords.Distinct().Count());
        foreach(var p in passwords){Assert.Equal(24,p.Length);Assert.Contains(p,char.IsUpper);Assert.Contains(p,char.IsLower);Assert.Contains(p,char.IsDigit);Assert.Contains(p,c=>!char.IsLetterOrDigit(c));}
    }
    [Theory]
    [InlineData("nombre@example.invalid",true)]
    [InlineData("Nombre <nombre@example.invalid>",false)]
    [InlineData("nombre@example.invalid\r\nBcc: otro@example.invalid",false)]
    [InlineData("sin correo",false)]
    public void Delivery_requires_only_the_registered_address(string value,bool valid)=>Assert.Equal(valid,AccountPassword.ValidEmail(value));

    [Fact]
    public async Task Keycloak_is_prepared_disabled_with_temporary_password_and_no_institutional_roles()
    {
        var handler=new Handler();var provider=new KeycloakAccountIdentityProvider(new HttpClient(handler),Options.Create(new AccountIdentityOptions{
            ServerUrl="https://identity.example.invalid",Issuer="https://identity.example.invalid/realms/pmgm",ClientSecret="synthetic-test-only"}));
        var member=Guid.NewGuid();var org=Guid.NewGuid();var password=AccountPassword.Generate();
        var prepared=await provider.PrepareDisabledAsync(new("Hermano Ficticio","miembro@example.invalid",member,org,false,false,"12345678-5"),password,TestContext.Current.CancellationToken);
        Assert.True(prepared.Created);Assert.Equal(handler.Subject,prepared.Subject);
        using var user=JsonDocument.Parse(handler.Bodies.Single(x=>x.Path.EndsWith("/users")).Body);
        Assert.False(user.RootElement.GetProperty("enabled").GetBoolean());
        Assert.Equal("12345678-5",user.RootElement.GetProperty("username").GetString());
        Assert.Equal("miembro@example.invalid",user.RootElement.GetProperty("email").GetString());
        Assert.Equal("UPDATE_PASSWORD",user.RootElement.GetProperty("requiredActions")[0].GetString());
        Assert.Equal(member.ToString(),user.RootElement.GetProperty("attributes").GetProperty("pmgm_member_id")[0].GetString());
        using var credential=JsonDocument.Parse(handler.Bodies.Single(x=>x.Path.EndsWith("/reset-password")).Body);
        Assert.True(credential.RootElement.GetProperty("temporary").GetBoolean());
        Assert.Equal(password,credential.RootElement.GetProperty("value").GetString());
        Assert.DoesNotContain(handler.Bodies,x=>x.Path.Contains("role-mappings"));
        await provider.EnableAsync(prepared.Subject,TestContext.Current.CancellationToken);
        await provider.RemoveAsync(prepared.Subject,TestContext.Current.CancellationToken);
        Assert.Equal("DELETE",handler.Methods.Last());
    }
    [Fact]
    public async Task Superuser_email_change_sends_the_full_representation_and_reports_the_technical_reason()
    {
        var handler=new EmailChangeHandler();
        var provider=new KeycloakAccountIdentityProvider(new HttpClient(handler),Options.Create(new AccountIdentityOptions{
            ServerUrl="https://identity.example.invalid",Issuer="https://identity.example.invalid/realms/pmgm",ClientSecret="synthetic-test-only"}));
        var subject=Guid.NewGuid().ToString();
        Assert.True(await provider.ChangeSuperuserEmailAsync(subject,"Nuevo@Example.Invalid",TestContext.Current.CancellationToken));
        using var sent=JsonDocument.Parse(handler.PutBody!);
        Assert.Equal("nuevo@example.invalid",sent.RootElement.GetProperty("username").GetString());
        Assert.Equal("nuevo@example.invalid",sent.RootElement.GetProperty("email").GetString());
        Assert.False(sent.RootElement.GetProperty("emailVerified").GetBoolean());
        Assert.Equal("Soporte",sent.RootElement.GetProperty("firstName").GetString());
        Assert.Equal("superuser",sent.RootElement.GetProperty("attributes").GetProperty("pmgm_account_kind")[0].GetString());
        handler.PutStatus=HttpStatusCode.BadRequest;
        var failure=await Assert.ThrowsAsync<AccountDeliveryException>(()=>provider.ChangeSuperuserEmailAsync(subject,"otro@example.invalid",TestContext.Current.CancellationToken));
        Assert.Equal("keycloak_400:error-user-attribute-required",failure.Detail);
    }
    [Fact]
    public async Task Superuser_email_change_keeps_the_login_name_when_the_realm_makes_it_read_only()
    {
        var handler=new EmailChangeHandler{UsernameReadOnly=true};
        var provider=new KeycloakAccountIdentityProvider(new HttpClient(handler),Options.Create(new AccountIdentityOptions{
            ServerUrl="https://identity.example.invalid",Issuer="https://identity.example.invalid/realms/pmgm",ClientSecret="synthetic-test-only"}));
        Assert.False(await provider.ChangeSuperuserEmailAsync(Guid.NewGuid().ToString(),"nuevo@example.invalid",TestContext.Current.CancellationToken));
        Assert.Equal(2,handler.Puts);
        using var sent=JsonDocument.Parse(handler.PutBody!);
        Assert.Equal("viejo@example.invalid",sent.RootElement.GetProperty("username").GetString());
        Assert.Equal("nuevo@example.invalid",sent.RootElement.GetProperty("email").GetString());
    }
    private sealed class EmailChangeHandler:HttpMessageHandler
    {
        public string? PutBody;public HttpStatusCode PutStatus=HttpStatusCode.NoContent;public bool UsernameReadOnly;public int Puts;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var path=request.RequestUri!.AbsolutePath;
            if(path.EndsWith("/protocol/openid-connect/token"))return Json("{\"access_token\":\"t\",\"expires_in\":300}");
            if(request.Method==HttpMethod.Get&&path.Contains("/users/"))
                return Json("{\"id\":\"x\",\"username\":\"viejo@example.invalid\",\"email\":\"viejo@example.invalid\",\"firstName\":\"Soporte\",\"lastName\":\"Ficticio\",\"attributes\":{\"pmgm_managed\":[\"active-member-accounts\"],\"pmgm_account_kind\":[\"superuser\"]}}");
            if(request.Method==HttpMethod.Put){PutBody=await request.Content!.ReadAsStringAsync(ct);Puts++;
                if(UsernameReadOnly&&!PutBody.Contains("\"username\":\"viejo@example.invalid\""))return new(HttpStatusCode.BadRequest){Content=new StringContent("{\"errorMessage\":\"error-user-attribute-read-only\"}")};
                return PutStatus==HttpStatusCode.NoContent?new(HttpStatusCode.NoContent):new(PutStatus){Content=new StringContent("{\"errorMessage\":\"error-user-attribute-required\"}")};}
            return new(HttpStatusCode.NoContent);
        }
        private static HttpResponseMessage Json(string body)=>new(HttpStatusCode.OK){Content=new StringContent(body,System.Text.Encoding.UTF8,"application/json")};
    }
    // Regla del PO (22-10): el rol global Máster jamás se concede desde esta vía; el superusuario no lo recibe.
    [Fact]
    public async Task Master_role_is_never_granted_and_superuser_gets_order_scope_without_global_role()
    {
        var handler=new Handler();var provider=new KeycloakAccountIdentityProvider(new HttpClient(handler),Options.Create(new AccountIdentityOptions{
            ServerUrl="https://identity.example.invalid",Issuer="https://identity.example.invalid/realms/pmgm",ClientSecret="synthetic-test-only"}));
        await Assert.ThrowsAsync<AccountConflictException>(()=>provider.PrepareDisabledAsync(new("Otro Master","master@example.invalid",null,null,true),AccountPassword.Generate(),TestContext.Current.CancellationToken));
        Assert.Empty(handler.Bodies);
        await provider.PrepareDisabledAsync(new("Soporte Ficticio","soporte@example.invalid",null,null,false,true),AccountPassword.Generate(),TestContext.Current.CancellationToken);
        Assert.DoesNotContain(handler.Bodies,x=>x.Path.Contains("role-mappings"));
        using var user=JsonDocument.Parse(handler.Bodies.Single(x=>x.Path.EndsWith("/users")).Body);
        var attributes=user.RootElement.GetProperty("attributes");
        Assert.Equal("order",attributes.GetProperty("pmgm_scope")[0].GetString());
        Assert.Equal("superuser",attributes.GetProperty("pmgm_account_kind")[0].GetString());
    }
    [Fact]
    public async Task Master_inventory_includes_legacy_qa_admin_but_never_reclassifies_it_as_managed()
    {
        var handler=new InventoryHandler();
        var provider=new KeycloakAccountIdentityProvider(new HttpClient(handler),Options.Create(
            new AccountIdentityOptions {ServerUrl="https://identity.example.invalid",
                Issuer="https://identity.example.invalid/realms/pmgm",ClientSecret="synthetic-test-only"}));
        var inventory=await provider.ListInventoryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3,inventory.Count);
        var qa=Assert.Single(inventory,u=>u.Username=="qa.admin");
        Assert.True(qa.Protected);
        Assert.False(qa.Managed);
        Assert.Equal("legacy_protected",qa.Kind);
        Assert.Equal("provisioned",qa.Origin);
        var master=Assert.Single(inventory,u=>u.Username=="admin");
        Assert.True(master.Protected);
        var managed=Assert.Single(inventory,u=>u.Kind=="superuser");
        Assert.True(managed.Managed);
        Assert.False(managed.Protected);
        Assert.Contains(handler.Paths,p=>p.Contains("users?first=0&max=100",StringComparison.Ordinal));
        Assert.DoesNotContain(handler.Paths,p=>p.Contains("pmgm_managed:",StringComparison.Ordinal));
        // El listado histórico (no master) no cambia por esta nueva API.
        Assert.Empty(await provider.ListAsync(TestContext.Current.CancellationToken));
    }

    private sealed class InventoryHandler:HttpMessageHandler
    {
        public readonly List<string> Paths=[];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var url=request.RequestUri!.ToString();Paths.Add(url);
            if(url.EndsWith("/token",StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
                    Content=JsonContent.Create(new { access_token="synthetic-token" })});
            var users=new[]{
                new {id=Guid.NewGuid().ToString(),username="qa.admin",firstName="QA",lastName="Ficticio",enabled=true,
                    attributes=new Dictionary<string,string[]> {["pmgm_scope"]=["order"]}},
                new {id=Guid.NewGuid().ToString(),username="admin",firstName="Master",lastName="Bootstrap",enabled=true,
                    attributes=new Dictionary<string,string[]> {["pmgm_scope"]=["order"]}},
                new {id=Guid.NewGuid().ToString(),username="soporte@example.invalid",firstName="Super",lastName="Usuario",enabled=true,
                    attributes=new Dictionary<string,string[]> {["pmgm_managed"]=["active-member-accounts"],
                        ["pmgm_account_kind"]=["superuser"]}}
            };
            if(url.Contains("users?first=",StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
                    Content=JsonContent.Create(users)});
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
                Content=new StringContent("[]")});
        }
    }

    private sealed class Handler:HttpMessageHandler
    {
        public readonly string Subject=Guid.NewGuid().ToString();public List<(string Path,string Body)> Bodies=[];public List<string> Methods=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var path=request.RequestUri!.AbsolutePath;Methods.Add(request.Method.Method);
            if(path.EndsWith("/token"))return new(HttpStatusCode.OK){Content=new StringContent("{\"access_token\":\"synthetic-token\"}")};
            if(request.Content is not null)Bodies.Add((path,await request.Content.ReadAsStringAsync(ct)));
            if(path.EndsWith("/roles/platform_superadmin"))return new(HttpStatusCode.OK){Content=new StringContent("{\"id\":\"synthetic-role\",\"name\":\"platform_superadmin\"}")};
            if(request.Method==HttpMethod.Get)return new(HttpStatusCode.OK){Content=new StringContent("[]")};
            if(request.Method==HttpMethod.Post){var r=new HttpResponseMessage(HttpStatusCode.Created);r.Headers.Location=new Uri("https://identity.example.invalid/admin/realms/pmgm/users/"+Subject);return r;}
            return new(HttpStatusCode.NoContent);
        }
    }
}
