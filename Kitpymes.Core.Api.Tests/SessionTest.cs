#pragma warning disable KPY0013 // Los tests prueban también la clase obsoleta ApiSession, que sigue hasta la 3.0.0.
using System;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kitpymes.Core.Api.ApiSession;
using Kitpymes.Core.Api.ApiSession.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using SessionOptions = Kitpymes.Core.Api.ApiSession.Settings.SessionOptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.Api.Tests
{
    [TestClass]
    public class SessionTest
    {
        [TestInitialize]
        [TestCleanup]
        public void ClearSession()
        {
            ApiSession.ApiSession.Clear();
            ApiSession.ApiSession.IsDevelopment = false;
            ApiSession.ApiSession.IsMultitenancy = false;
        }

        [TestMethod]
        public void Clear_Passing_Session_Returns_OnlyRequestValuesReset()
        {
            ApiSession.ApiSession.Key = "clave";
            ApiSession.ApiSession.IsDevelopment = true;
            ApiSession.ApiSession.IsAutenticated = true;
            ApiSession.ApiSession.IsMultitenancy = true;
            ApiSession.ApiSession.User = new UserSession();
            ApiSession.ApiSession.Tenant = new TenantSession();

            ApiSession.ApiSession.Clear();

            Assert.IsTrue(ApiSession.ApiSession.IsDevelopment, "Clear apaga IsDevelopment, que es de la aplicación.");
            Assert.IsTrue(ApiSession.ApiSession.IsMultitenancy, "Clear apaga IsMultitenancy, que es de la aplicación.");
            Assert.IsNull(ApiSession.ApiSession.Key);
            Assert.IsFalse(ApiSession.ApiSession.IsAutenticated);
            Assert.IsNull(ApiSession.ApiSession.User);
            Assert.IsNull(ApiSession.ApiSession.Tenant);
        }

        [TestMethod]
        public async Task OutsideRequest_Passing_TwoAsyncFlows_Returns_OwnSessionEach()
        {
            var firstWrote = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondWrote = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<string?> first;
            Task<string?> second;

            // Dos trabajos de fondo que no salen de ninguna sesión (como dos servicios que arrancan con el host).
            using (ExecutionContext.SuppressFlow())
            {
                first = Task.Run(async () =>
                {
                    ApiSession.ApiSession.User = new UserSession { Email = "ana@kitpymes.com" };
                    firstWrote.SetResult();
                    await secondWrote.Task.ConfigureAwait(false);
                    return ApiSession.ApiSession.User?.Email;
                });

                second = Task.Run(async () =>
                {
                    await firstWrote.Task.ConfigureAwait(false);
                    var seen = ApiSession.ApiSession.User?.Email;
                    ApiSession.ApiSession.User = new UserSession { Email = "beto@kitpymes.com" };
                    secondWrote.SetResult();
                    return seen;
                });
            }

            var seenBySecond = await second.WaitAsync(TimeSpan.FromSeconds(30));
            var seenByFirst = await first.WaitAsync(TimeSpan.FromSeconds(30));

            Assert.IsNull(seenBySecond, "Un trabajo de fondo ve el usuario de otro.");
            Assert.AreEqual("ana@kitpymes.com", seenByFirst, "Otro trabajo de fondo pisa el usuario de éste.");
        }

        [TestMethod]
        public async Task Request_Passing_MiddlewareBeforeLoadSession_Returns_OwnSessionKeptAndNotShared()
        {
            await using var app = await TestApp.StartAsync(
                s => s.LoadSession(o => o.WithEnabled()),
                a =>
                {
                    // Un middleware anterior a LoadSession que lee y escribe la sesión.
                    a.Use(async (context, next) =>
                    {
                        context.Response.Headers["X-Seen-Before"] = ApiSession.ApiSession.User?.Email ?? string.Empty;

                        var email = context.Request.Headers["X-Before-Email"].ToString();
                        if (!string.IsNullOrEmpty(email))
                        {
                            ApiSession.ApiSession.User = new UserSession { Email = email };
                        }

                        await next(context);
                    });
                    a.LoadSession();
                });
            using var client = app.Client();

            using var first = new HttpRequestMessage(HttpMethod.Get, "/session");
            first.Headers.Add("X-Before-Email", "ana@kitpymes.com");
            using var firstResponse = await client.SendAsync(first);
            firstResponse.EnsureSuccessStatusCode();
            using var firstBody = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());

            using var second = new HttpRequestMessage(HttpMethod.Get, "/session");
            using var secondResponse = await client.SendAsync(second);
            secondResponse.EnsureSuccessStatusCode();

            Assert.AreEqual("ana@kitpymes.com", firstBody.RootElement.GetProperty("email").GetString(), "LoadSession borra lo que escribió un middleware anterior en la misma petición.");
            Assert.AreEqual(string.Empty, secondResponse.Headers.GetValues("X-Seen-Before").Single(), "Un middleware anterior a LoadSession ve el usuario de la petición anterior.");
        }

        [TestMethod]
        public void LoadSession_Passing_Disabled_Returns_NothingRegistered()
        {
            var services = new ServiceCollection();

            services.LoadSession(o => o.WithEnabled(false));
            services.LoadSession((SessionSettings?)null);

            Assert.IsFalse(services.Any(x => x.ServiceType == typeof(SessionSettings)));
        }

        [TestMethod]
        public void LoadSession_Passing_Enabled_Returns_SettingsRegisteredAndMultitenancy()
        {
            var services = new ServiceCollection();

            services.LoadSession(o => o.WithEnabled().WithMultitenancy());

            using var provider = services.BuildServiceProvider();
            Assert.IsTrue(provider.GetRequiredService<SessionSettings>().IsMultitenancy);
            Assert.IsTrue(ApiSession.ApiSession.IsMultitenancy);
        }

        [TestMethod]
        public async Task Request_Passing_BearerAndUserClaim_Returns_AuthenticatedSession()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            var session = await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com");

            Assert.AreEqual("True", session.GetProperty("authenticated").GetString());
            Assert.AreEqual("ana@kitpymes.com", session.GetProperty("email").GetString());
            Assert.IsFalse(string.IsNullOrEmpty(session.GetProperty("key").GetString()));
            Assert.IsFalse(ApiSession.ApiSession.IsDevelopment);

            // La sesión era de la petición: fuera de ella no queda nada.
            Assert.IsNull(ApiSession.ApiSession.Key);
            Assert.IsNull(ApiSession.ApiSession.User);
            Assert.IsFalse(ApiSession.ApiSession.IsAutenticated);
        }

        [TestMethod]
        public async Task Request_Passing_NoBearer_Returns_NotAuthenticated()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            var session = await GetSessionAsync(client, bearer: false, email: "ana@kitpymes.com");

            Assert.AreEqual("False", session.GetProperty("authenticated").GetString());
            Assert.AreEqual(JsonValueKind.Null, session.GetProperty("email").ValueKind);
        }

        [TestMethod]
        public async Task Request_Passing_SessionDisabled_Returns_NotAuthenticated()
        {
            await using var app = await StartAsync(o => o.WithEnabled(false));
            using var client = app.Client();

            var session = await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com");

            Assert.AreEqual("False", session.GetProperty("authenticated").GetString());
        }

        [TestMethod]
        public async Task Request_Passing_SubdomainOfActiveTenant_Returns_ThatTenant()
        {
            var acme = new TenantSession { Name = "Acme", Subdomain = "acme", IsActive = true };
            var inactive = new TenantSession { Name = "Inactivo", Subdomain = "inactivo", IsActive = false };
            await using var app = await StartAsync(o => o.WithEnabled().WithMultitenancy().WithTenants(acme, inactive));

            using var acmeClient = app.Client("http://acme.kitpymes.com");
            var session = await GetSessionAsync(acmeClient, bearer: false, email: null);
            Assert.AreEqual("Acme", session.GetProperty("tenant").GetString());

            using var inactiveClient = app.Client("http://inactivo.kitpymes.com");
            session = await GetSessionAsync(inactiveClient, bearer: false, email: null);
            Assert.AreEqual(JsonValueKind.Null, session.GetProperty("tenant").ValueKind);
        }

        [TestMethod]
        public async Task Request_Passing_NoBearerAfterBearerRequest_Returns_NoUserFromPreviousRequest()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();
            await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com");

            var session = await GetSessionAsync(client, bearer: false, email: null);

            Assert.AreEqual(JsonValueKind.Null, session.GetProperty("email").ValueKind, "La petición sin token ve al usuario de la anterior.");
            Assert.AreEqual("False", session.GetProperty("authenticated").GetString());
        }

        [TestMethod]
        public async Task Request_Passing_OtherUserAfterBearerRequest_Returns_OtherUser()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();
            await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com");

            var session = await GetSessionAsync(client, bearer: true, email: "beto@kitpymes.com");

            Assert.AreEqual("beto@kitpymes.com", session.GetProperty("email").GetString(), "La petición de otro usuario ve al usuario de la anterior.");
            Assert.AreEqual("True", session.GetProperty("authenticated").GetString());
        }

        [TestMethod]
        public async Task Request_Passing_ConcurrentRequestOfOtherTenantAndUser_Returns_OwnTenantAndUser()
        {
            SessionGate.Reset();
            var acme = new TenantSession { Name = "Acme", Subdomain = "acme", IsActive = true };
            var beta = new TenantSession { Name = "Beta", Subdomain = "beta", IsActive = true };
            await using var app = await StartAsync(o => o.WithEnabled().WithMultitenancy().WithTenants(acme, beta));
            using var acmeClient = app.Client("http://acme.kitpymes.com");
            using var betaClient = app.Client("http://beta.kitpymes.com");

            // La de Acme se para a mitad; mientras, entra y termina la de Beta; después sigue la de Acme.
            var waiting = GetSessionAsync(acmeClient, bearer: true, email: "ana@kitpymes.com", path: "/session/wait");
            JsonElement other;
            try
            {
                await SessionGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
                other = await GetSessionAsync(betaClient, bearer: true, email: "beto@kitpymes.com");
            }
            finally
            {
                // Pase lo que pase, la de Acme no se queda esperando al parar el host.
                SessionGate.Release.TrySetResult();
            }

            var session = await waiting;

            Assert.AreEqual("Acme", session.GetProperty("tenant").GetString(), "Una petición ve el inquilino de otra que llegó a la vez.");
            Assert.AreEqual("ana@kitpymes.com", session.GetProperty("email").GetString(), "Una petición ve el usuario de otra que llegó a la vez.");
            Assert.AreEqual("Beta", other.GetProperty("tenant").GetString());
            Assert.AreEqual("beto@kitpymes.com", other.GetProperty("email").GetString());
        }

        [TestMethod]
        public void LoadSession_Passing_EnabledTwice_Returns_ScopedSessionAndOneStartupFilter()
        {
            var services = new ServiceCollection();

            services.LoadSession(o => o.WithEnabled());
            services.LoadSession(o => o.WithEnabled());

            Assert.AreEqual(ServiceLifetime.Scoped, services.Single(x => x.ServiceType == typeof(IApiSession)).Lifetime);
            Assert.AreEqual(1, services.Count(x => x.ServiceType == typeof(IStartupFilter)));
        }

        [TestMethod]
        public void LoadSession_Passing_Disabled_Returns_NoInjectedSession()
        {
            var services = new ServiceCollection();

            services.LoadSession(o => o.WithEnabled(false));

            Assert.IsFalse(services.Any(x => x.ServiceType == typeof(IApiSession)));
            Assert.IsFalse(services.Any(x => x.ServiceType == typeof(IStartupFilter)));
        }

        [TestMethod]
        public async Task Request_Passing_BearerAndUserClaim_Returns_InjectedSessionSameAsStatic()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            var session = await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com", path: "/session/injected");

            Assert.AreEqual("True", session.GetProperty("authenticated").GetString());
            Assert.AreEqual("ana@kitpymes.com", session.GetProperty("email").GetString());
            Assert.IsFalse(string.IsNullOrEmpty(session.GetProperty("key").GetString()));
            Assert.AreEqual("False", session.GetProperty("development").GetString());
            Assert.AreEqual("False", session.GetProperty("multitenancy").GetString());
            Assert.AreEqual("True", session.GetProperty("sameAsStatic").GetString(), "IApiSession y ApiSession no ven la misma sesión en la petición.");
            Assert.AreEqual("True", session.GetProperty("sameInChildScope").GetString(), "Un scope hijo de la petición no ve la sesión de la petición.");
        }

        [TestMethod]
        public async Task Request_Passing_DevelopmentAndMultitenancy_Returns_InjectedSessionWithBoth()
        {
            var acme = new TenantSession { Name = "Acme", Subdomain = "acme", IsActive = true };
            await using var app = await TestApp.StartAsync(
                s => s.LoadSession(o => o.WithEnabled().WithMultitenancy().WithTenants(acme)),
                a => a.LoadSession(),
                environment: "Development");
            using var client = app.Client("http://acme.kitpymes.com");

            var session = await GetSessionAsync(client, bearer: false, email: null, path: "/session/injected");

            Assert.AreEqual("True", session.GetProperty("development").GetString());
            Assert.AreEqual("True", session.GetProperty("multitenancy").GetString());
            Assert.AreEqual("Acme", session.GetProperty("tenant").GetString());
            Assert.AreEqual("False", session.GetProperty("authenticated").GetString());
        }

        [TestMethod]
        public async Task Request_Passing_ConcurrentRequestOfOtherTenantAndUser_Returns_OwnInjectedTenantAndUser()
        {
            SessionGate.Reset();
            var acme = new TenantSession { Name = "Acme", Subdomain = "acme", IsActive = true };
            var beta = new TenantSession { Name = "Beta", Subdomain = "beta", IsActive = true };
            await using var app = await StartAsync(o => o.WithEnabled().WithMultitenancy().WithTenants(acme, beta));
            using var acmeClient = app.Client("http://acme.kitpymes.com");
            using var betaClient = app.Client("http://beta.kitpymes.com");

            var waiting = GetSessionAsync(acmeClient, bearer: true, email: "ana@kitpymes.com", path: "/session/injected/wait");
            JsonElement other;
            try
            {
                await SessionGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
                other = await GetSessionAsync(betaClient, bearer: true, email: "beto@kitpymes.com", path: "/session/injected");
            }
            finally
            {
                SessionGate.Release.TrySetResult();
            }

            var session = await waiting;

            Assert.AreEqual("Acme", session.GetProperty("tenant").GetString());
            Assert.AreEqual("ana@kitpymes.com", session.GetProperty("email").GetString());
            Assert.AreEqual("True", session.GetProperty("sameAsStatic").GetString());
            Assert.AreEqual("Beta", other.GetProperty("tenant").GetString());
            Assert.AreEqual("beto@kitpymes.com", other.GetProperty("email").GetString());
        }

        [TestMethod]
        public async Task Request_Passing_SettingsRegisteredWithoutLoadSession_Returns_SessionOfEachRequest()
        {
            // Sin LoadSession en los servicios no hay IApiSession: el middleware abre la sesión de la petición él solo.
            ApiSession.ApiSession.IsDevelopment = true;
            await using var app = await TestApp.StartAsync(
                s => s.AddSingleton(new SessionSettings { Enabled = true }),
                a =>
                {
                    a.Use(async (context, next) =>
                    {
                        var email = context.Request.Headers["X-Test-Email"].ToString();
                        if (!string.IsNullOrEmpty(email))
                        {
                            var user = JsonSerializer.Serialize(new UserSession { Id = "1", Email = email });
                            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ApiSessionClaimTypes.User, user) }, "Test"));
                        }

                        await next(context);
                    });
                    a.LoadSession();
                },
                preserveExecutionContext: true);
            using var client = app.Client();
            Assert.IsFalse(ApiSession.ApiSession.IsDevelopment, "IsDevelopment no se fija al arrancar.");

            // El flujo del test tiene su propia sesión: las peticiones no deben usarla.
            ApiSession.ApiSession.User = new UserSession { Email = "fuera@kitpymes.com" };

            var first = await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com");
            var second = await GetSessionAsync(client, bearer: false, email: null);

            Assert.AreEqual("ana@kitpymes.com", first.GetProperty("email").GetString());
            Assert.AreEqual(JsonValueKind.Null, second.GetProperty("email").ValueKind, "La petición sin token ve al usuario de la anterior o del flujo que la lanzó.");
            Assert.AreEqual("fuera@kitpymes.com", ApiSession.ApiSession.User?.Email, "Una petición escribe en la sesión del flujo que la lanzó.");
        }

        [TestMethod]
        public async Task Start_Passing_SettingsWithMultitenancyRegisteredWithoutLoadSession_Returns_StaticMultitenancy()
        {
            await using var app = await TestApp.StartAsync(
                s => s.AddSingleton(new SessionSettings { Enabled = true, IsMultitenancy = true }),
                a => a.LoadSession());

            Assert.IsTrue(ApiSession.ApiSession.IsMultitenancy, "IsMultitenancy no se fija al arrancar sin LoadSession en los servicios.");
        }

        [TestMethod]
        public async Task Request_Passing_WritesThroughInjectedSessionAndKeyBefore_Returns_SeenByStaticAndKeyKept()
        {
            await using var app = await TestApp.StartAsync(
                s => s.LoadSession(o => o.WithEnabled()),
                a =>
                {
                    a.Use(async (context, next) =>
                    {
                        ApiSession.ApiSession.Key = "clave-de-antes";
                        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ApiSessionClaimTypes.User, JsonSerializer.Serialize(new UserSession { Email = "ana@kitpymes.com" })) }, "Test"));
                        await next(context);
                    });
                    a.LoadSession();
                    a.Use(async (context, next) =>
                    {
                        context.RequestServices.GetRequiredService<IApiSession>().Tenant = new TenantSession { Name = "Escrito" };
                        await next(context);
                    });
                });
            using var client = app.Client();

            var session = await GetSessionAsync(client, bearer: true, email: null);

            Assert.AreEqual("Escrito", session.GetProperty("tenant").GetString(), "Lo escrito en IApiSession no lo ve ApiSession.");
            Assert.AreEqual("clave-de-antes", session.GetProperty("key").GetString(), "LoadSession cambia la clave que ya tenía la petición.");
            Assert.AreEqual("ana@kitpymes.com", session.GetProperty("email").GetString());
        }

        [TestMethod]
        public void OutsideRequest_Passing_TwoScopes_Returns_OwnEmptySessionEach()
        {
            var services = new ServiceCollection();
            services.LoadSession(o => o.WithEnabled().WithMultitenancy());
            using var provider = services.BuildServiceProvider();
            using var first = provider.CreateScope();
            using var second = provider.CreateScope();

            var firstSession = first.ServiceProvider.GetRequiredService<IApiSession>();
            firstSession.User = new UserSession { Email = "ana@kitpymes.com" };
            var secondSession = second.ServiceProvider.GetRequiredService<IApiSession>();

            Assert.AreSame(firstSession, first.ServiceProvider.GetRequiredService<IApiSession>());
            Assert.IsNull(secondSession.User, "Un scope fuera de una petición ve la sesión de otro.");
            Assert.IsTrue(secondSession.IsMultitenancy);
            Assert.IsFalse(secondSession.IsAuthenticated);
        }

        [TestMethod]
        public async Task OutsideRequest_Passing_ScopeCreatedByWorkLaunchedFromEndedRequest_Returns_EmptySession()
        {
            SessionGate.Reset();
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            var session = await GetSessionAsync(client, bearer: true, email: "ana@kitpymes.com", path: "/session/launch");
            Assert.AreEqual("ana@kitpymes.com", session.GetProperty("email").GetString());

            // La petición ya ha terminado: el trabajo que lanzó crea ahora un scope.
            SessionGate.Release.TrySetResult();
            var seen = await SessionController.Launched!.WaitAsync(TimeSpan.FromSeconds(30));

            Assert.IsNull(seen, "Un scope creado después de la petición recibe la sesión de la petición.");
        }

        private static Task<TestApp> StartAsync(Action<SessionOptions> options)
            => TestApp.StartAsync(
                s => s.LoadSession(options),
                a =>
                {
                    // Lo que haría la autenticación: el usuario, con la claim de la sesión, a partir de una cabecera.
                    a.Use(async (context, next) =>
                    {
                        var email = context.Request.Headers["X-Test-Email"].ToString();
                        if (!string.IsNullOrEmpty(email))
                        {
                            var user = JsonSerializer.Serialize(new UserSession { Id = "1", Email = email, Role = "Admin" });
                            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ApiSession.ApiSession.UserClaimType, user) }, "Test"));
                        }

                        await next(context);
                    });
                    a.LoadSession();
                });

        private static async Task<JsonElement> GetSessionAsync(HttpClient client, bool bearer, string? email, string path = "/session")
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (bearer)
            {
                request.Headers.Add("Authorization", "Bearer token-de-prueba");
            }

            if (email is not null)
            {
                request.Headers.Add("X-Test-Email", email);
            }

            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return document.RootElement.Clone();
        }
    }
}
