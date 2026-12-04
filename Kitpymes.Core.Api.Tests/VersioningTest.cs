using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Kitpymes.Core.Api.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Versioning;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.Api.Tests
{
    [TestClass]
    public class VersioningTest
    {
        [TestMethod]
        public async Task Get_Passing_VersionHeader_Returns_ThatVersion()
        {
            await using var app = await TestApp.StartAsync(s => s.LoadApiVersioning(o => o.WithEnabled()), a => a.LoadApiVersioning(true));
            using var client = app.Client();

            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/values");
            request.Headers.Add("api-version", "2.0");
            using var response = await client.SendAsync(request);

            Assert.AreEqual("v2", await response.Content.ReadAsStringAsync());
        }

        [TestMethod]
        public async Task Get_Passing_NoVersion_Returns_DefaultVersionAndSupportedVersionsHeader()
        {
            await using var app = await TestApp.StartAsync(s => s.LoadApiVersioning(o => o.WithEnabled()), a => a.LoadApiVersioning(true));
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/api/values", UriKind.Relative));

            Assert.AreEqual("v1", await response.Content.ReadAsStringAsync());
            var supported = string.Join(",", response.Headers.GetValues("api-supported-versions"));
            StringAssert.Contains(supported, "1.0");
            StringAssert.Contains(supported, "2.0");
        }

        [TestMethod]
        public async Task Get_Passing_NoVersionAndNotAssumed_Returns_BadRequest()
        {
            await using var app = await TestApp.StartAsync(
                s => s.LoadApiVersioning(o => o.WithEnabled().WithAssumeDefaultVersionWhenUnspecified(false)),
                a => a.LoadApiVersioning(true));
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/api/values", UriKind.Relative));

            Assert.AreEqual(400, (int)response.StatusCode);
        }

        [TestMethod]
        public async Task Get_Passing_OtherDefaultVersion_Returns_ThatVersion()
        {
            await using var app = await TestApp.StartAsync(s => s.LoadApiVersioning(o => o.WithEnabled().WithMajorVersion(2)), a => a.LoadApiVersioning(true));
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/api/values", UriKind.Relative));

            Assert.AreEqual("v2", await response.Content.ReadAsStringAsync());
        }

        [TestMethod]
        public async Task Get_Passing_QueryStringReader_Returns_VersionFromQuery()
        {
            await using var app = await TestApp.StartAsync(
                s => s.LoadApiVersioning(o => o.WithEnabled().WithApiVersionReader(new QueryStringApiVersionReader("v"))),
                a => a.LoadApiVersioning(true));
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/api/values?v=2.0", UriKind.Relative));

            Assert.AreEqual("v2", await response.Content.ReadAsStringAsync());
        }

        [TestMethod]
        public void LoadApiVersioning_Passing_Disabled_Returns_NothingRegistered()
        {
            var services = new ServiceCollection();

            services.LoadApiVersioning(o => o.WithEnabled(false));

            Assert.IsFalse(services.Any(x => x.ServiceType == typeof(IApiVersionDescriptionProvider)));
            Assert.IsFalse(services.Any(x => x.ServiceType == typeof(IConfigureOptions<ApiVersioningOptions>)));
        }

        [TestMethod]
        public void LoadApiVersioning_Passing_Settings_Returns_OptionsApplied()
        {
            var services = new ServiceCollection();

            services.LoadApiVersioning(o => o.WithEnabled().WithMajorVersion(3).WithMinorVersion(1).WithReportApiVersions(false).WithGroupNameFormat("'v'V").WithSubstituteApiVersionInUrl(false));

            using var provider = services.BuildServiceProvider();
            var versioning = provider.GetRequiredService<IOptions<ApiVersioningOptions>>().Value;
            var explorer = provider.GetRequiredService<IOptions<ApiExplorerOptions>>().Value;
            Assert.AreEqual(new ApiVersion(3, 1), versioning.DefaultApiVersion);
            Assert.IsFalse(versioning.ReportApiVersions);
            Assert.IsTrue(versioning.AssumeDefaultVersionWhenUnspecified);
            Assert.AreEqual("'v'V", explorer.GroupNameFormat);
            Assert.IsFalse(explorer.SubstituteApiVersionInUrl);
        }

        [TestMethod]
        public void LoadApiVersioning_Passing_Configuration_Returns_OptionsFromItAndReaderOverride()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Enabled"] = "true", ["MajorVersion"] = "2", ["MinorVersion"] = "5" })
                .Build();
            var reader = new QueryStringApiVersionReader("v");
            var services = new ServiceCollection();

            services.LoadApiVersioning(configuration, reader);

            using var provider = services.BuildServiceProvider();
            var versioning = provider.GetRequiredService<IOptions<ApiVersioningOptions>>().Value;
            Assert.AreEqual(new ApiVersion(2, 5), versioning.DefaultApiVersion);
            Assert.AreSame(reader, versioning.ApiVersionReader);
        }

        [TestMethod]
        public void LoadApiVersioning_Passing_EmptyConfiguration_Throws()
        {
            var configuration = new ConfigurationBuilder().Build();

            Assert.ThrowsExactly<Kitpymes.Core.Shared.Util.SharedException>(() => new ServiceCollection().LoadApiVersioning(configuration));
        }

        [TestMethod]
        public async Task LoadApiVersioning_Passing_AppDisabled_Returns_RequestsStillServed()
        {
            await using var app = await TestApp.StartAsync(s => s.LoadApiVersioning(o => o.WithEnabled()), a => a.LoadApiVersioning());
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/api/values", UriKind.Relative));

            Assert.AreEqual("v1", await response.Content.ReadAsStringAsync());
        }
    }
}
