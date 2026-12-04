using Kitpymes.Core.Api.ApiSession;
using Kitpymes.Core.Api.ApiSession.Settings;
using Kitpymes.Core.Api.Spa.Settings;
using Kitpymes.Core.Api.Spa.Settings.Angular;
using Kitpymes.Core.Api.Swagger.Settings;
using Kitpymes.Core.Api.Versioning.Settings;
using Microsoft.AspNetCore.Mvc.Versioning;
using Microsoft.AspNetCore.Mvc.Versioning.Conventions;
using Microsoft.OpenApi.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.Api.Tests
{
    [TestClass]
    public class SettingsTest
    {
        [TestMethod]
        public void VersioningSettings_Passing_Nothing_Returns_Defaults()
        {
            var settings = new VersioningSettings();

            Assert.IsFalse(settings.Enabled);
            Assert.AreEqual(1, settings.MajorVersion);
            Assert.AreEqual(0, settings.MinorVersion);
            Assert.IsTrue(settings.AssumeDefaultVersionWhenUnspecified);
            Assert.IsTrue(settings.ReportApiVersions);
            Assert.IsTrue(settings.SubstituteApiVersionInUrl);
            Assert.AreEqual("'v'VVV", settings.GroupNameFormat);
            Assert.IsInstanceOfType<HeaderApiVersionReader>(settings.ApiVersionReader);
            Assert.IsNull(settings.Conventions);
        }

        [TestMethod]
        public void VersioningSettings_Passing_NullsAndBlank_Returns_ValuesKept()
        {
            var settings = new VersioningSettings
            {
                Enabled = true,
                MajorVersion = 3,
                MinorVersion = 2,
                AssumeDefaultVersionWhenUnspecified = false,
                ReportApiVersions = false,
                SubstituteApiVersionInUrl = false,
                GroupNameFormat = "'v'V",
            };
            var reader = settings.ApiVersionReader;

            settings.Enabled = null;
            settings.MajorVersion = null;
            settings.MinorVersion = null;
            settings.AssumeDefaultVersionWhenUnspecified = null;
            settings.ReportApiVersions = null;
            settings.SubstituteApiVersionInUrl = null;
            settings.GroupNameFormat = " ";
            settings.ApiVersionReader = null;

            Assert.IsTrue(settings.Enabled);
            Assert.AreEqual(3, settings.MajorVersion);
            Assert.AreEqual(2, settings.MinorVersion);
            Assert.IsFalse(settings.AssumeDefaultVersionWhenUnspecified);
            Assert.IsFalse(settings.ReportApiVersions);
            Assert.IsFalse(settings.SubstituteApiVersionInUrl);
            Assert.AreEqual("'v'V", settings.GroupNameFormat);
            Assert.AreSame(reader, settings.ApiVersionReader);
        }

        [TestMethod]
        public void VersioningOptions_Passing_Everything_Returns_Settings()
        {
            var reader = new QueryStringApiVersionReader("v");
            var conventions = new ApiVersionConventionBuilder();

            var settings = new VersioningOptions()
                .WithEnabled()
                .WithMajorVersion(4)
                .WithMinorVersion(5)
                .WithAssumeDefaultVersionWhenUnspecified(false)
                .WithReportApiVersions(false)
                .WithSubstituteApiVersionInUrl(false)
                .WithGroupNameFormat("'v'V")
                .WithApiVersionReader(reader)
                .WithConventions(conventions)
                .ApiVersioningSettings;

            Assert.IsTrue(settings.Enabled);
            Assert.AreEqual(4, settings.MajorVersion);
            Assert.AreEqual(5, settings.MinorVersion);
            Assert.IsFalse(settings.AssumeDefaultVersionWhenUnspecified);
            Assert.IsFalse(settings.ReportApiVersions);
            Assert.IsFalse(settings.SubstituteApiVersionInUrl);
            Assert.AreEqual("'v'V", settings.GroupNameFormat);
            Assert.AreSame(reader, settings.ApiVersionReader);
            Assert.AreSame(conventions, settings.Conventions);
        }

        [TestMethod]
        public void VersioningOptions_Passing_DefaultArguments_Returns_Defaults()
        {
            var settings = new VersioningOptions()
                .WithMajorVersion()
                .WithMinorVersion()
                .WithAssumeDefaultVersionWhenUnspecified()
                .WithReportApiVersions()
                .WithSubstituteApiVersionInUrl()
                .WithGroupNameFormat()
                .ApiVersioningSettings;

            Assert.IsFalse(settings.Enabled);
            Assert.AreEqual(VersioningSettings.DefaultMajorVersion, settings.MajorVersion);
            Assert.AreEqual(VersioningSettings.DefaultMinorVersion, settings.MinorVersion);
            Assert.AreEqual(VersioningSettings.DefaultAssumeDefaultVersionWhenUnspecified, settings.AssumeDefaultVersionWhenUnspecified);
            Assert.AreEqual(VersioningSettings.DefaultReportApiVersions, settings.ReportApiVersions);
            Assert.AreEqual(VersioningSettings.DefaultSubstituteApiVersionInUrl, settings.SubstituteApiVersionInUrl);
            Assert.AreEqual(VersioningSettings.DefaultGroupNameFormat, settings.GroupNameFormat);
        }

        [TestMethod]
        public void SwaggerSettings_Passing_Nothing_Returns_Defaults()
        {
            var settings = new SwaggerSettings();

            Assert.IsFalse(settings.Enabled);
            Assert.AreEqual(string.Empty, settings.RoutePrefixWithSlash);
            Assert.AreEqual("Bearer", settings.Security.Title);
            Assert.AreEqual("Authorization", settings.Security.Name);
            Assert.AreEqual("Bearer", settings.Security.Scheme);
            Assert.AreEqual("JWT", settings.Security.BearerFormat);
            Assert.AreEqual(SwaggerSecuritySettings.DefaultDescription, settings.Security.Description);
            Assert.AreEqual((int)ParameterLocation.Header, settings.Security.ParameterLocation);
            Assert.AreEqual((int)SecuritySchemeType.Http, settings.Security.SecurityType);
            Assert.IsNotNull(settings.Contact);
            Assert.IsNotNull(settings.License);
            Assert.IsNull(settings.XmlComments);
        }

        [TestMethod]
        public void SwaggerSettings_Passing_RoutePrefix_Returns_PrefixWithSlash()
        {
            Assert.AreEqual("docs/", new SwaggerSettings { RoutePrefix = "docs" }.RoutePrefixWithSlash);
        }

        [TestMethod]
        public void SwaggerSettings_Passing_NullEnabled_Returns_ValueKept()
        {
            var settings = new SwaggerSettings { Enabled = true };

            settings.Enabled = null;

            Assert.IsTrue(settings.Enabled);
        }

        [TestMethod]
        public void SwaggerSecuritySettings_Passing_BlankOrUnknownValues_Returns_ValuesKept()
        {
            var security = new SwaggerSecuritySettings
            {
                Title = "t",
                Name = "n",
                Scheme = "s",
                Description = "d",
                ParameterLocation = (int)ParameterLocation.Query,
                SecurityType = (int)SecuritySchemeType.ApiKey,
            };

            security.Title = " ";
            security.Name = null;
            security.Scheme = string.Empty;
            security.Description = null;
            security.ParameterLocation = 99;
            security.SecurityType = null;

            Assert.AreEqual("t", security.Title);
            Assert.AreEqual("n", security.Name);
            Assert.AreEqual("s", security.Scheme);
            Assert.AreEqual("d", security.Description);
            Assert.AreEqual((int)ParameterLocation.Query, security.ParameterLocation);
            Assert.AreEqual((int)SecuritySchemeType.ApiKey, security.SecurityType);
        }

        [TestMethod]
        public void SwaggerOptions_Passing_Everything_Returns_Settings()
        {
            var contact = new ContactSettings { Name = "Kitpymes", Email = "info@kitpymes.com", Path = "https://kitpymes.com" };
            var license = new LicenseSettings { Name = "MIT", Path = "https://opensource.org/licenses/MIT" };
            var security = new SwaggerSecuritySettings { Scheme = "Token" };

            var settings = new SwaggerOptions()
                .WithEnabled()
                .WithRoutePrefix("docs")
                .WithVersion("1.2")
                .WithTitle("Título")
                .WithDescription("Descripción")
                .WithTermsOfServiceUrl("https://kitpymes.com/terminos")
                .WithContact(contact)
                .WithLicense(license)
                .WithSecurity(security)
                .WithXmlComments(typeof(SettingsTest).Assembly)
                .SwaggerSettings;

            Assert.IsTrue(settings.Enabled);
            Assert.AreEqual("docs", settings.RoutePrefix);
            Assert.AreEqual("1.2", settings.Version);
            Assert.AreEqual("Título", settings.Title);
            Assert.AreEqual("Descripción", settings.Description);
            Assert.AreEqual("https://kitpymes.com/terminos", settings.TermsOfServicePath);
            Assert.AreSame(contact, settings.Contact);
            Assert.AreSame(license, settings.License);
            Assert.AreSame(security, settings.Security);
            Assert.AreSame(typeof(SettingsTest).Assembly, settings.XmlComments);
        }

        [TestMethod]
        public void AngularSettings_Passing_Nothing_Returns_Defaults()
        {
            var settings = new AngularSettings();

            Assert.IsFalse(settings.Enabled);
            Assert.AreEqual("ClientApp", settings.SourcePath);
            Assert.AreEqual("start", settings.NpmScript);
            Assert.AreEqual("https://localhost:4200", settings.BaseUri);
        }

        [TestMethod]
        public void AngularSettings_Passing_NullsAndBlank_Returns_ValuesKept()
        {
            var settings = new AngularSettings { Enabled = true, SourcePath = "web", NpmScript = "serve", BaseUri = "http://localhost:4300" };

            settings.Enabled = null;
            settings.SourcePath = " ";
            settings.NpmScript = null;
            settings.BaseUri = string.Empty;

            Assert.IsTrue(settings.Enabled);
            Assert.AreEqual("web", settings.SourcePath);
            Assert.AreEqual("serve", settings.NpmScript);
            Assert.AreEqual("http://localhost:4300", settings.BaseUri);
        }

        [TestMethod]
        public void SpaOptions_Passing_Angular_Returns_Settings()
        {
            var settings = new SpaOptions()
                .WithEnabled()
                .WithAngular(o => o.WithEnabled().WithSourcePath("web").WithNpmScript("serve").WithBaseUri("http://localhost:4300"))
                .SpaSettings;

            Assert.IsTrue(settings.Enabled);
            Assert.IsTrue(settings.AngularSettings!.Enabled);
            Assert.AreEqual("web", settings.AngularSettings.SourcePath);
            Assert.AreEqual("serve", settings.AngularSettings.NpmScript);
            Assert.AreEqual("http://localhost:4300", settings.AngularSettings.BaseUri);
        }

        [TestMethod]
        public void AngularOptions_Passing_DefaultArguments_Returns_Defaults()
        {
            var settings = new AngularOptions().WithSourcePath().WithNpmScript().WithBaseUri().AngularSettings;

            Assert.AreEqual(SpaBaseSettings.DefaultSourcePath, settings.SourcePath);
            Assert.AreEqual(SpaBaseSettings.DefaultNpmScript, settings.NpmScript);
            Assert.AreEqual(SpaBaseSettings.DefaultBaseUri, settings.BaseUri);
        }

        [TestMethod]
        public void SpaSettings_Passing_NullEnabled_Returns_ValueKept()
        {
            var settings = new SpaSettings { Enabled = true };

            settings.Enabled = null;

            Assert.IsTrue(settings.Enabled);
            Assert.IsNull(settings.AngularSettings);
        }

        [TestMethod]
        public void SessionSettings_Passing_Nothing_Returns_Defaults()
        {
            var settings = new SessionSettings();

            Assert.IsFalse(settings.Enabled);
            Assert.IsFalse(settings.IsMultitenancy);
            Assert.IsNull(settings.User);
            Assert.IsNull(settings.Tenants);
        }

        [TestMethod]
        public void SessionSettings_Passing_Nulls_Returns_ValuesKept()
        {
            var settings = new SessionSettings { Enabled = true, IsMultitenancy = true };

            settings.Enabled = null;
            settings.IsMultitenancy = null;

            Assert.IsTrue(settings.Enabled);
            Assert.IsTrue(settings.IsMultitenancy);
        }

        [TestMethod]
        public void SessionOptions_Passing_Nothing_Returns_NoSettings()
        {
            Assert.IsNull(new SessionOptions().SessionSettings);
        }

        [TestMethod]
        public void SessionOptions_Passing_Everything_Returns_SettingsWithAllTenants()
        {
            var acme = new TenantSession { Name = "Acme", Subdomain = "acme", IsActive = true };
            var other = new TenantSession { Name = "Otra", Subdomain = "otra" };

            var settings = new SessionOptions()
                .WithEnabled()
                .WithMultitenancy()
                .WithTenants(acme)
                .WithTenants(other)
                .SessionSettings!;

            Assert.IsTrue(settings.Enabled);
            Assert.IsTrue(settings.IsMultitenancy);
            CollectionAssert.AreEqual(new[] { acme, other }, settings.Tenants);
        }

        [TestMethod]
        public void TenantSession_Passing_Name_Returns_IsMasterOnlyForMaster()
        {
            Assert.IsTrue(new TenantSession { Name = "Master" }.IsMaster);
            Assert.IsFalse(new TenantSession { Name = "master" }.IsMaster);
            Assert.IsFalse(new TenantSession().IsMaster);
        }
    }
}
