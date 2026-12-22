using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Kitpymes.Core.Api.ApiSession;
using Microsoft.VisualStudio.TestTools.UnitTesting;

// SessionGate y la salida de errores de la consola son del proceso: los tests no pueden ir en paralelo.
[assembly: DoNotParallelize]

namespace Kitpymes.Core.Api.Tests
{
    /// <summary>Una aplicación en memoria (TestServer) con los controladores de este ensamblado.</summary>
    internal sealed class TestApp : IAsyncDisposable
    {
        private readonly IHost _host;

        private TestApp(IHost host) => _host = host;

        public IServiceProvider Services => _host.Services;

        public static async Task<TestApp> StartAsync(
            Action<IServiceCollection> services,
            Action<IApplicationBuilder>? beforeRouting = null,
            string? contentRoot = null,
            string environment = "Production",
            bool preserveExecutionContext = false)
        {
            var host = new HostBuilder()
                .ConfigureWebHost(web =>
                {
                    web.UseTestServer(o => o.PreserveExecutionContext = preserveExecutionContext);

                    // Fijo: la sesión mira si es Development, y la máquina puede tener ASPNETCORE_ENVIRONMENT puesto.
                    web.UseEnvironment(environment);

                    if (contentRoot is not null)
                    {
                        web.UseContentRoot(contentRoot);
                    }

                    web.ConfigureServices(s =>
                    {
                        s.AddControllers().AddApplicationPart(typeof(TestApp).Assembly);
                        services(s);

                        // La pone LoadApiVersioning; sin ella, las rutas de ThingsController no dejan arrancar el enrutado.
                        s.PostConfigure<RouteOptions>(o => o.ConstraintMap.TryAdd("apiVersion", typeof(ApiVersionRouteConstraint)));
                    });

                    web.Configure(app =>
                    {
                        beforeRouting?.Invoke(app);
                        app.UseRouting();
                        app.UseEndpoints(e => e.MapControllers());
                    });
                })
                .Build();

            await host.StartAsync();

            return new TestApp(host);
        }

        public HttpClient Client(string? baseAddress = null)
        {
            var client = _host.GetTestClient();

            if (baseAddress is not null)
            {
                client.BaseAddress = new Uri(baseAddress);
            }

            return client;
        }

        public async ValueTask DisposeAsync()
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/values")]
    public sealed class ValuesV1Controller : ControllerBase
    {
        /// <summary>Valores de la versión 1.</summary>
        [HttpGet]
        public string Get() => "v1";

        /// <summary>Sólo con sesión.</summary>
        [Authorize]
        [HttpGet("private")]
        public string GetPrivate() => "privado";
    }

    [ApiController]
    [ApiVersion("2.0")]
    [Route("api/values")]
    public sealed class ValuesV2Controller : ControllerBase
    {
        [HttpGet]
        public string Get() => "v2";
    }

    /// <summary>La misma acción con la versión en la ruta y sin ella.</summary>
    [ApiController]
    [ApiVersion("1.0")]
    [ApiVersion("2.0")]
    [Route("things")]
    [Route("v{version:apiVersion}/things")]
    public sealed class ThingsController : ControllerBase
    {
        [HttpGet]
        public string Get() => "cosas";
    }

    /// <summary>La acción la declara la base, y quién entra lo dice cada controlador.</summary>
    [ApiController]
    public abstract class InheritedActionController : ControllerBase
    {
        [HttpGet]
        public string Get() => "heredada";
    }

    [Authorize]
    public abstract class ProtectedActionController : InheritedActionController
    {
        [HttpGet("mine")]
        public string GetMine() => "protegida";
    }

    [ApiVersionNeutral]
    [AllowAnonymous]
    [Route("inherited/public")]
    public sealed class InheritedPublicController : ProtectedActionController
    {
    }

    [ApiVersionNeutral]
    [Authorize]
    [Route("inherited/private")]
    public sealed class InheritedPrivateController : InheritedActionController
    {
    }

    /// <summary>Para parar una petición a mitad y meter otra mientras tanto.</summary>
    internal static class SessionGate
    {
        public static TaskCompletionSource Entered { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public static TaskCompletionSource Release { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public static void Reset()
        {
            Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>Devuelve lo que la sesión de Api ha cargado en esta petición.</summary>
    [ApiController]
    [ApiVersionNeutral]
    [Route("session")]
    public sealed class SessionController : ControllerBase
    {
        // Sin LoadSession en los servicios no hay sesión.
        private IApiSession? Session => HttpContext.RequestServices.GetService<IApiSession>();

        [HttpGet]
        public IDictionary<string, string?> Get() => new Dictionary<string, string?>
        {
            ["authenticated"] = (Session?.IsAuthenticated == true).ToString(),
            ["email"] = Session?.User?.Email,
            ["tenant"] = Session?.Tenant?.Name,
            ["key"] = Session?.Key,
        };

        /// <summary>Lo que ve la sesión inyectada (IApiSession) en esta petición.</summary>
        [HttpGet("injected")]
        public IDictionary<string, string?> GetInjected([FromServices] IApiSession session) => new Dictionary<string, string?>
        {
            ["authenticated"] = session.IsAuthenticated.ToString(),
            ["email"] = session.User?.Email,
            ["tenant"] = session.Tenant?.Name,
            ["key"] = session.Key,
            ["development"] = session.IsDevelopment.ToString(),
            ["multitenancy"] = session.IsMultitenancy.ToString(),
            ["sameInChildScope"] = SameInChildScope(session).ToString(),
        };

        private bool SameInChildScope(IApiSession session)
        {
            using var scope = HttpContext.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
            return ReferenceEquals(session, scope.ServiceProvider.GetRequiredService<IApiSession>());
        }

        /// <summary>Lo mismo, pero espera a que el test la suelte: entretanto llega otra petición.</summary>
        [HttpGet("wait")]
        public async Task<IDictionary<string, string?>> GetAfterWait()
        {
            SessionGate.Entered.TrySetResult();
            await SessionGate.Release.Task.ConfigureAwait(false);
            return Get();
        }

        /// <summary>El trabajo que lanza /session/launch: el email que ve un scope creado cuando el test lo suelta.</summary>
        public static Task<string?>? Launched { get; private set; }

        /// <summary>Lanza un trabajo que, cuando el test lo suelta, crea un scope y lee su IApiSession.</summary>
        [HttpGet("launch")]
        public IDictionary<string, string?> Launch()
        {
            var factory = HttpContext.RequestServices.GetRequiredService<IServiceScopeFactory>();
            Launched = Task.Run(async () =>
            {
                await SessionGate.Release.Task.ConfigureAwait(false);
                using var scope = factory.CreateScope();
                return scope.ServiceProvider.GetRequiredService<IApiSession>().User?.Email;
            });

            return Get();
        }

        /// <summary>Como la anterior, con la sesión inyectada.</summary>
        [HttpGet("injected/wait")]
        public async Task<IDictionary<string, string?>> GetInjectedAfterWait([FromServices] IApiSession session)
        {
            SessionGate.Entered.TrySetResult();
            await SessionGate.Release.Task.ConfigureAwait(false);
            return GetInjected(session);
        }
    }
}
