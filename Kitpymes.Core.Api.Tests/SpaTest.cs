using System;
using System.Linq;
using System.Threading.Tasks;
using Kitpymes.Core.Api.Spa;
using Kitpymes.Core.Api.Spa.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SpaServices.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kitpymes.Core.Api.Tests
{
    [TestClass]
    public class SpaTest
    {
        [TestMethod]
        public void LoadSpa_Passing_RootPath_Returns_StaticFilesRegistered()
        {
            var services = new ServiceCollection();

            services.LoadSpa("web/dist");

            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(ISpaStaticFileProvider)));
        }

        [TestMethod]
        public void LoadSpa_Passing_DefaultRootPath_Returns_ClientAppDist()
        {
            Assert.AreEqual("ClientApp/dist", SpaServiceCollectionExtensions.DefaultRootPath);

            var services = new ServiceCollection();
            services.LoadSpa();

            Assert.IsTrue(services.Any(x => x.ServiceType == typeof(ISpaStaticFileProvider)));
        }

        [TestMethod]
        public void LoadSpa_Passing_BlankRootPath_Returns_NothingRegistered()
        {
            var services = new ServiceCollection();

            services.LoadSpa(" ");

            Assert.IsFalse(services.Any(x => x.ServiceType == typeof(ISpaStaticFileProvider)));
        }

        [TestMethod]
        public void LoadSpa_Passing_NullSettings_Throws()
        {
            var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());

            Assert.ThrowsExactly<Kitpymes.Core.Shared.Util.SharedException>(() => app.LoadSpa((SpaSettings)null!));
        }

        [TestMethod]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public async Task Request_Passing_SpaOrAngularDisabled_Returns_NoSpaMiddleware(bool spa, bool angular)
        {
            await using var app = await TestApp.StartAsync(
                _ => { },
                a => a.LoadSpa(o => o.WithEnabled(spa).WithAngular(x => x.WithEnabled(angular))));
            using var client = app.Client();

            using var response = await client.GetAsync(new Uri("/cualquier-ruta", UriKind.Relative));

            Assert.AreEqual(404, (int)response.StatusCode);
        }
    }
}
