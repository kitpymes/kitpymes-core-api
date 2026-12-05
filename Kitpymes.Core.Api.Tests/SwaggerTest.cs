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
        public async Task SwaggerJson_Passing_Enabled_Returns_YamlCopyInContentRoot()
        {
            using var document = await GetDocumentAsync(o => o.WithEnabled());

            var yaml = Path.Combine(_contentRoot, "swagger.yaml");
            Assert.IsTrue(File.Exists(yaml));
            StringAssert.Contains(await File.ReadAllTextAsync(yaml), "/api/values");
        }

        [TestMethod]
        public async Task SwaggerJson_Passing_TextWithVersionAndRef_Returns_YamlOpenApiWithTextIntact()
        {
            const string description = "Compatible con OAuth 2.0; ver ref: RFC 6750";
            var errors = new StringWriter();
            var previous = Console.Error;
            Console.SetError(errors);
            try
            {
                using var document = await GetDocumentAsync(o => o.WithEnabled().WithDescription(description));
            }
            finally
            {
                Console.SetError(previous);
            }

            var path = Path.Combine(_contentRoot, "swagger.yaml");
            Assert.IsTrue(File.Exists(path), "No se ha escrito swagger.yaml: " + errors);
            Assert.AreEqual(string.Empty, errors.ToString());
            var yaml = await File.ReadAllTextAsync(path);

            StringAssert.Contains(yaml, description, "El yaml cambia el texto de la descripción: " + yaml);
            StringAssert.StartsWith(yaml, "openapi: 3.0", "El yaml no es un documento OpenAPI: " + yaml);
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
