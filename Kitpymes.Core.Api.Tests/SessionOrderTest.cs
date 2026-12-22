using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using Kitpymes.Core.Api.ApiSession;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.Api.Tests
{
    /// <summary>
    /// LoadSession delante de la autenticación deja la sesión sin usuario: se ve al arrancar, y sólo entonces. Con las dos
    /// formas de montar la aplicación, porque WebApplication añade la autenticación por su cuenta si nadie la pone.
    /// </summary>
    [TestClass]
    public class SessionOrderTest
    {
        private static readonly Dictionary<string, Action<IApplicationBuilder>> Wrong = new()
        {
            ["delante"] = a =>
            {
                a.LoadSession();
                a.UseAuthentication();
            },
            ["con una autenticación propia delante, que habría valido"] = a =>
            {
                a.Use(async (context, next) =>
                {
                    context.User = (await context.AuthenticateAsync()).Principal!;
                    await next(context);
                });
                a.LoadSession();
                a.UseAuthentication();
            },
            ["las dos en una rama"] = a => a.UseWhen(_ => true, x =>
            {
                x.LoadSession();
                x.UseAuthentication();
            }),
        };

        private static readonly Dictionary<string, Action<IApplicationBuilder>> Right = new()
        {
            ["detrás"] = a =>
            {
                a.UseAuthentication();
                a.LoadSession();
            },
            ["en una rama, detrás"] = a =>
            {
                a.UseAuthentication();
                a.UseWhen(_ => true, x => x.LoadSession());
            },
            ["delante, para el inquilino, y detrás"] = a =>
            {
                a.LoadSession();
                a.UseAuthentication();
                a.LoadSession();
            },
            ["con una autenticación propia"] = a =>
            {
                a.Use(async (context, next) =>
                {
                    context.User = (await context.AuthenticateAsync()).Principal!;
                    await next(context);
                });
                a.LoadSession();
            },
        };

        public static IEnumerable<object[]> WrongCases() => Cases(Wrong);

        public static IEnumerable<object[]> RightCases() => Cases(Right);

        [TestMethod]
        [DynamicData(nameof(WrongCases))]
        public async Task Start_Passing_LoadSessionBeforeAuthentication_Throws(string caso, bool webApplication)
        {
            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => StartAsync(Wrong[caso], webApplication), caso);

            StringAssert.Contains(exception.Message, "después de UseAuthentication");
        }

        [TestMethod]
        [DynamicData(nameof(RightCases))]
        public async Task Start_Passing_LoadSessionWithTheUser_Returns_Session(string caso, bool webApplication)
        {
            using var host = await StartAsync(Right[caso], webApplication);

            Assert.AreEqual("ana@kitpymes.com", await EmailAsync(host), caso);
        }

        [TestMethod]
        public async Task Start_Passing_WebApplicationWithoutUseAuthentication_Returns_Session()
        {
            // La autenticación la pone WebApplication delante de todo.
            using var host = await StartAsync(a => a.LoadSession(), webApplication: true);

            Assert.AreEqual("ana@kitpymes.com", await EmailAsync(host));
        }

        [TestMethod]
        public async Task Start_Passing_LoadSessionInABranchBeforeAuthentication_ThrowsOnlyWithoutWebApplication()
        {
            static void Order(IApplicationBuilder a)
            {
                a.UseWhen(_ => true, x => x.LoadSession());
                a.UseAuthentication();
            }

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => StartAsync(Order, webApplication: false));

            // Límite conocido: las ramas de WebApplication no ven lo que se añade fuera después. Si esto cambia, quitarlo de las notas.
            using var host = await StartAsync(Order, webApplication: true);
            Assert.IsNull(await EmailAsync(host));
        }

        private static IEnumerable<object[]> Cases(Dictionary<string, Action<IApplicationBuilder>> orders)
        {
            foreach (var order in orders.Keys)
            {
                yield return [order, true];
                yield return [order, false];
            }
        }

        private static async Task<string?> EmailAsync(IHost host)
        {
            using var client = host.GetTestClient();
            using var body = JsonDocument.Parse(await client.GetStringAsync("/session"));

            return body.RootElement.GetProperty("email").GetString();
        }

        private static async Task<IHost> StartAsync(Action<IApplicationBuilder> order, bool webApplication)
        {
            var host = webApplication ? NewWebApplication(order) : NewHost(order);

            try
            {
                await host.StartAsync();
                return host;
            }
            catch
            {
                host.Dispose();
                throw;
            }
        }

        private static IHost NewWebApplication(Action<IApplicationBuilder> order)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            Services(builder.Services);
            var application = builder.Build();
            order(application);
            application.MapControllers();
            return application;
        }

        private static IHost NewHost(Action<IApplicationBuilder> order) => new HostBuilder()
            .ConfigureWebHost(web => web.UseTestServer().ConfigureServices(Services).Configure(a =>
            {
                order(a);
                a.UseRouting();
                a.UseEndpoints(e => e.MapControllers());
            }))
            .Build();

        private static void Services(IServiceCollection services)
        {
            services.AddControllers().AddApplicationPart(typeof(TestApp).Assembly);
            services.PostConfigure<Microsoft.AspNetCore.Routing.RouteOptions>(o => o.ConstraintMap.TryAdd("apiVersion", typeof(Microsoft.AspNetCore.Mvc.Routing.ApiVersionRouteConstraint)));
            services.LoadSession(o => o.WithEnabled());
            services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, UserHandler>("Test", null);
            services.AddAuthorization();
        }

        private sealed class UserHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
        {
            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                var identity = new ClaimsIdentity(new[] { new Claim(ApiSessionClaimTypes.User, "{\"Email\":\"ana@kitpymes.com\"}") }, "Test");

                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
            }
        }
    }
}
