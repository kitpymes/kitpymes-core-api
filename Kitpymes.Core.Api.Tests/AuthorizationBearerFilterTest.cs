using System.Linq;
using System.Reflection;
using Kitpymes.Core.Api.Swagger.Filters;
using Kitpymes.Core.Api.Swagger.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Kitpymes.Core.Api.Tests
{
    [TestClass]
    public class AuthorizationBearerFilterTest
    {
        [TestMethod]
        public void Apply_Passing_AuthorizeWithAndWithoutPolicy_Returns_OnlyThePoliciesOnce()
        {
            var services = new ServiceCollection();
            services.AddSingleton(Options.Create(new SwaggerSettings()));
            using var provider = services.BuildServiceProvider();
            var operation = new OpenApiOperation();
            var method = typeof(PoliciesController).GetMethod(nameof(PoliciesController.Act), BindingFlags.Public | BindingFlags.Instance)!;

            new AuthorizationBearerFilter(provider).Apply(operation, new OperationFilterContext(new ApiDescription(), null!, null!, method));

            var scopes = operation.Security.Single().Single().Value;
            CollectionAssert.AreEqual(new[] { "Admin" }, scopes.ToArray(), "Los scopes llevan un nulo o se repiten: " + string.Join(",", scopes.Select(x => x ?? "null")));
        }

        [TestMethod]
        public void Apply_Passing_AllowAnonymousAction_Returns_NoSecurity()
        {
            var services = new ServiceCollection();
            services.AddSingleton(Options.Create(new SwaggerSettings()));
            using var provider = services.BuildServiceProvider();
            var operation = new OpenApiOperation();
            var method = typeof(PoliciesController).GetMethod(nameof(PoliciesController.ActAnonymous), BindingFlags.Public | BindingFlags.Instance)!;

            new AuthorizationBearerFilter(provider).Apply(operation, new OperationFilterContext(new ApiDescription(), null!, null!, method));

            Assert.AreEqual(0, operation.Security.Count, "Una acción con [AllowAnonymous] sale con candado.");
        }

        [Authorize]
        [Authorize(Policy = "Admin")]
        public class PoliciesController
        {
            [Authorize(Policy = "Admin")]
            public void Act()
            {
            }

            [AllowAnonymous]
            public void ActAnonymous()
            {
            }
        }
    }
}
