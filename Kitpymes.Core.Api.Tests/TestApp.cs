#pragma warning disable KPY0013 // Los tests prueban también la clase obsoleta ApiSession, que sigue hasta la 3.0.0.
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Kitpymes.Core.Api.ApiSession;
using Microsoft.VisualStudio.TestTools.UnitTesting;

// La sesión de Api guarda su estado en estáticos (ApiSession): los tests no pueden ir en paralelo.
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
        [HttpGet]
        public IDictionary<string, string?> Get() => new Dictionary<string, string?>
        {
            ["authenticated"] = ApiSession.ApiSession.IsAutenticated.ToString(),
            ["email"] = ApiSession.ApiSession.User?.Email,
            ["tenant"] = ApiSession.ApiSession.Tenant?.Name,
            ["key"] = ApiSession.ApiSession.Key,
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
            ["sameAsStatic"] = (ReferenceEquals(session.User, ApiSession.ApiSession.User) && session.Key == ApiSession.ApiSession.Key).ToString(),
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
