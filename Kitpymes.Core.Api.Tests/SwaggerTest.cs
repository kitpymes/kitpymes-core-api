using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Kitpymes.Core.Api.Swagger;
using Kitpymes.Core.Api.Swagger.Settings;
using Kitpymes.Core.Api.Versioning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Swashbuckle.AspNetCore.Swagger;
using SwaggerOptions = Kitpymes.Core.Api.Swagger.Settings.SwaggerOptions;

namespace Kitpymes.Core.Api.Tests
{
    [TestClass]
    public class SwaggerTest
    {
        private string _contentRoot = string.Empty;

        [TestInitialize]
        public void CreateContentRoot()
        {
            _contentRoot = Path.Combine(Path.GetTempPath(), "kitpymes-api-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_contentRoot);
        }

        [TestCleanup]
        public void DeleteContentRoot() => Directory.Delete(_contentRoot, true);

        [TestMethod]
        public async Task SwaggerJson_Passing_Enabled_Returns_DocumentWithInfoAndSecurity()
        {
            using var document = await GetDocumentAsync(o => o
                .WithEnabled()
                .WithTitle("API de pruebas")
                .WithDescription("Descripción")
                .WithContact(new ContactSettings { Name = "Kitpymes", Email = "info@kitpymes.com" })
                .WithLicense(new LicenseSettings { Name = "MIT" }));

            var root = document.RootElement;
            var info = root.GetProperty("info");
            Assert.AreEqual("API de pruebas", info.GetProperty("title").GetString());
            Assert.AreEqual("Descripción", info.GetProperty("description").GetString());
            Assert.AreEqual("1.0", info.GetProperty("version").GetString());
            Assert.AreEqual("Kitpymes", info.GetProperty("contact").GetProperty("name").GetString());
            Assert.AreEqual("MIT", info.GetProperty("license").GetProperty("name").GetString());

            // Por defecto, HTTP con el esquema Bearer (en OpenAPI, name e in sólo existen con apiKey).
            var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
            Assert.AreEqual("http", scheme.GetProperty("type").GetString());
            Assert.AreEqual("bearer", scheme.GetProperty("scheme").GetString()!.ToLowerInvariant());
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_ApiKeySecurity_Returns_SchemeWithNameAndLocation()
        {
            using var document = await GetDocumentAsync(o => o
                .WithEnabled()
                .WithSecurity(new SwaggerSecuritySettings { SecurityType = (int)Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey }));

            var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
            Assert.AreEqual("apiKey", scheme.GetProperty("type").GetString());
            Assert.AreEqual("Authorization", scheme.GetProperty("name").GetString());
            Assert.AreEqual("header", scheme.GetProperty("in").GetString());
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_Actions_Returns_500EverywhereAnd401OnlyWithAuthorize()
        {
            using var document = await GetDocumentAsync(o => o.WithEnabled());

            var paths = document.RootElement.GetProperty("paths");
            var publicResponses = paths.GetProperty("/api/values").GetProperty("get").GetProperty("responses");
            var privateResponses = paths.GetProperty("/api/values/private").GetProperty("get").GetProperty("responses");

            Assert.IsTrue(publicResponses.TryGetProperty("500", out _));
            Assert.IsFalse(publicResponses.TryGetProperty("401", out _));
            Assert.IsTrue(privateResponses.TryGetProperty("500", out _));
            Assert.IsTrue(privateResponses.TryGetProperty("401", out _));
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_Authorize_Returns_SecurityRequirementOnlyOnThatAction()
        {
            using var document = await GetDocumentAsync(o => o.WithEnabled());

            var paths = document.RootElement.GetProperty("paths");
            var publicAction = paths.GetProperty("/api/values").GetProperty("get");
            var privateAction = paths.GetProperty("/api/values/private").GetProperty("get");

            Assert.IsFalse(publicAction.TryGetProperty("security", out _));
            Assert.IsTrue(privateAction.GetProperty("security").EnumerateArray().Single().TryGetProperty("Bearer", out var scopes));

            // [Authorize] sin política: ningún scope (antes, [null]).
            Assert.AreEqual(0, scopes.GetArrayLength(), scopes.ToString());
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_InheritedActions_Returns_WhatTheirControllerSays()
        {
            using var document = await GetDocumentAsync(o => o.WithEnabled());

            var paths = document.RootElement.GetProperty("paths");
            var anonymous = paths.GetProperty("/inherited/public/mine").GetProperty("get");
            var authorized = paths.GetProperty("/inherited/private").GetProperty("get");

            Assert.IsFalse(anonymous.TryGetProperty("security", out _), "Una acción heredada por un controlador con [AllowAnonymous] sale con candado.");
            Assert.IsFalse(anonymous.GetProperty("responses").TryGetProperty("401", out _));
            Assert.IsTrue(authorized.TryGetProperty("security", out _), "Una acción heredada por un controlador con [Authorize] sale sin candado.");
            Assert.IsTrue(authorized.GetProperty("responses").TryGetProperty("401", out _));
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_ActionWithAndWithoutVersion_Returns_OneOfThemPerDocument()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            async Task<string> ThingsAsync(string version)
            {
                using var document = JsonDocument.Parse(await client.GetStringAsync(new Uri($"/swagger/{version}/swagger.json", UriKind.Relative)));
                return string.Join(" ", document.RootElement.GetProperty("paths").EnumerateObject().Select(x => x.Name).Where(x => x.Contains("things", StringComparison.Ordinal)));
            }

            Assert.AreEqual("/things", await ThingsAsync("v1"));
            StringAssert.StartsWith(await ThingsAsync("v2"), "/v");
            Assert.IsFalse((await ThingsAsync("v2")).Contains(' ', StringComparison.Ordinal), "La ruta sale repetida.");
        }

        [TestMethod]
        public async Task SwaggerYaml_Passing_TwoVersions_Returns_EachDocumentAndNoFileWritten()
        {
            const string description = "Compatible con OAuth 2.0; ver ref: RFC 6750";
            await using var app = await StartAsync(o => o.WithEnabled().WithDescription(description));
            using var client = app.Client();

            var v1 = await client.GetStringAsync(new Uri("/swagger/v1/swagger.yaml", UriKind.Relative));
            var v2 = await client.GetStringAsync(new Uri("/swagger/v2/swagger.yaml", UriKind.Relative));

            StringAssert.StartsWith(v1, "openapi: 3.0", "No es un documento OpenAPI: " + v1);
            StringAssert.Contains(v1, description);
            StringAssert.Contains(v1, "/api/values/private");
            Assert.IsFalse(v2.Contains("/api/values/private", StringComparison.Ordinal), "La v2 sale con las rutas de la v1.");
            Assert.IsFalse(File.Exists(Path.Combine(_contentRoot, "swagger.yaml")), "Pedir el documento escribe un fichero en el servidor.");
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_TwoVersions_Returns_EachDocumentWithItsVersion()
        {
            await using var app = await StartAsync(o => o.WithEnabled().WithTitle("API"));
            using var client = app.Client();

            using var v1 = JsonDocument.Parse(await client.GetStringAsync(new Uri("/swagger/v1/swagger.json", UriKind.Relative)));
            using var v2 = JsonDocument.Parse(await client.GetStringAsync(new Uri("/swagger/v2/swagger.json", UriKind.Relative)));

            Assert.AreEqual("2.0", v2.RootElement.GetProperty("info").GetProperty("version").GetString(), "El documento de la v2 sale con la versión de la v1.");
            Assert.AreEqual("1.0", v1.RootElement.GetProperty("info").GetProperty("version").GetString());
            Assert.AreEqual("API", v2.RootElement.GetProperty("info").GetProperty("title").GetString());
        }

        [TestMethod]
        public async Task SwaggerUi_Passing_Enabled_Returns_Page()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/swagger/index.html", UriKind.Relative));

            Assert.AreEqual(200, (int)response.StatusCode);
        }

        [TestMethod]
        public async Task SwaggerUi_Passing_TwoVersions_Returns_OneEndpointPerVersion()
        {
            await using var app = await StartAsync(o => o.WithEnabled());
            using var client = app.Client();

            var page = await client.GetStringAsync(new Uri("/swagger/index.html", UriKind.Relative));
            using var initializer = await client.GetAsync(new Uri("/swagger/swagger-initializer.js", UriKind.Relative));
            if (initializer.IsSuccessStatusCode)
            {
                page += await initializer.Content.ReadAsStringAsync();
            }

            StringAssert.Contains(page, "/swagger/v1/swagger.json");
            StringAssert.Contains(page, "/swagger/v2/swagger.json");
            StringAssert.Contains(page, "V2");
        }

        [TestMethod]
        public async Task LoadSwaggerApp_Passing_EnabledWithoutVersioning_Throws()
        {
            var exception = await Assert.ThrowsAsync<Exception>(() => TestApp.StartAsync(_ => { }, a => a.LoadSwagger(true), _contentRoot));

            var chain = exception;
            while (chain is not null and not Kitpymes.Core.Shared.Util.SharedException)
            {
                chain = chain.InnerException;
            }

            Assert.IsNotNull(chain, "Sin el versionado, LoadSwagger(true) tiene que fallar por su comprobación: " + exception);
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_DisabledInServicesAndApp_Returns_NotFoundAndNoGenerator()
        {
            await using var app = await StartAsync(o => o.WithEnabled(false), useSwagger: false);
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/swagger/v1/swagger.json", UriKind.Relative));

            Assert.AreEqual(404, (int)response.StatusCode);
            Assert.IsNull(app.Services.GetService<ISwaggerProvider>());
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_CustomScheme_Returns_RequirementReferencingThatScheme()
        {
            using var document = await GetDocumentAsync(o => o
                .WithEnabled()
                .WithSecurity(new SwaggerSecuritySettings { Scheme = "Propio" }));

            var root = document.RootElement;
            var requirement = root.GetProperty("paths").GetProperty("/api/values/private").GetProperty("get").GetProperty("security").EnumerateArray().Single();
            Assert.IsTrue(requirement.TryGetProperty("Propio", out _), "El requisito de seguridad apunta a un esquema que no existe: " + requirement);
            Assert.IsTrue(root.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Propio", out _));
        }

        private async Task<JsonDocument> GetDocumentAsync(Action<SwaggerOptions> options)
        {
            await using var app = await StartAsync(options);
            using var client = app.Client();

            var json = await client.GetStringAsync(new Uri("/swagger/v1/swagger.json", UriKind.Relative));

            return JsonDocument.Parse(json);
        }

        private Task<TestApp> StartAsync(Action<SwaggerOptions> options, bool useSwagger = true)
            => TestApp.StartAsync(
                s => s.LoadApiVersioning(o => o.WithEnabled()).LoadSwagger(options),
                a => a.LoadApiVersioning(true).LoadSwagger(useSwagger),
                _contentRoot);
    }
}
