using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Kitpymes.Core.Api.Swagger.Filters;
using Kitpymes.Core.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Kitpymes.Core.Api.Tests
{
    /// <summary>Los filtros de Swagger, uno a uno, con operaciones y documentos hechos a mano.</summary>
    [TestClass]
    public class SwaggerFiltersTest
    {
        #region StatusCodesFilter

        [TestMethod]
        public void StatusCodes_Passing_OperationWithResponses_Returns_500AddedAndOthersKept()
        {
            var operation = new OpenApiOperation { Responses = new OpenApiResponses { ["200"] = new OpenApiResponse { Description = "Bien" } } };

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(PublicController), nameof(PublicController.Act)));

            Assert.AreEqual("Bien", operation.Responses["200"].Description);
            Assert.AreEqual(SharedResource.MsgFriendlyUnexpectedError, operation.Responses["500"].Description);
            Assert.IsFalse(operation.Responses.ContainsKey("401"));
        }

        [TestMethod]
        public void StatusCodes_Passing_AuthorizeOnBaseClass_Returns_401()
        {
            var operation = new OpenApiOperation();

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(DerivedFromAuthorizedController), nameof(DerivedFromAuthorizedController.Act)));

            Assert.AreEqual(SharedResource.MsgUnauthorizedAccess, operation.Responses["401"].Description);
        }

        [TestMethod]
        public void StatusCodes_Passing_AuthorizeOnOverriddenMethod_Returns_401()
        {
            var operation = new OpenApiOperation();

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(OverridingController), nameof(OverridingController.Act)));

            Assert.IsTrue(operation.Responses.ContainsKey("401"));
        }

        [TestMethod]
        public void StatusCodes_Passing_401AlreadyThere_Returns_ItKept()
        {
            var operation = new OpenApiOperation { Responses = new OpenApiResponses { ["401"] = new OpenApiResponse { Description = "Propia" } } };

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(DerivedFromAuthorizedController), nameof(DerivedFromAuthorizedController.Act)));

            Assert.AreEqual("Propia", operation.Responses["401"].Description);
            Assert.AreEqual(2, operation.Responses.Count);
        }

        #endregion StatusCodesFilter

        #region DefaultValuesFilter

        [TestMethod]
        public void DefaultValues_Passing_RouteAndDefault_Returns_RequiredAndDefaultSet()
        {
            var id = new OpenApiParameter { Name = "id", Schema = new OpenApiSchema() };
            var other = new OpenApiParameter { Name = "otro", Schema = new OpenApiSchema(), Description = "Sin tocar" };
            var operation = new OpenApiOperation { Parameters = new List<OpenApiParameter> { id, other } };
            var context = OperationContext(typeof(PublicController), nameof(PublicController.Act));
            context.ApiDescription.ParameterDescriptions.Add(new ApiParameterDescription
            {
                Name = "id",
                RouteInfo = new ApiParameterRouteInfo { IsOptional = false },
                DefaultValue = 5,
            });

            new DefaultValuesFilter().Apply(operation, context);

            Assert.IsTrue(id.Required);
            Assert.AreEqual("5", ((OpenApiString)id.Schema.Default).Value);
            Assert.IsFalse(other.Required);
            Assert.IsNull(other.Schema.Default);
            Assert.AreEqual("Sin tocar", other.Description);
        }

        [TestMethod]
        public void DefaultValues_Passing_OptionalRouteAndExistingValues_Returns_ThemKept()
        {
            var required = new OpenApiParameter { Name = "a", Required = true, Schema = new OpenApiSchema { Default = new OpenApiString("7") } };
            var optional = new OpenApiParameter { Name = "b", Schema = new OpenApiSchema() };
            var operation = new OpenApiOperation { Parameters = new List<OpenApiParameter> { required, optional } };
            var context = OperationContext(typeof(PublicController), nameof(PublicController.Act));
            context.ApiDescription.ParameterDescriptions.Add(new ApiParameterDescription { Name = "a", RouteInfo = new ApiParameterRouteInfo { IsOptional = true }, DefaultValue = 5 });
            context.ApiDescription.ParameterDescriptions.Add(new ApiParameterDescription { Name = "b", RouteInfo = new ApiParameterRouteInfo { IsOptional = true } });

            new DefaultValuesFilter().Apply(operation, context);

            Assert.IsTrue(required.Required);
            Assert.AreEqual("7", ((OpenApiString)required.Schema.Default).Value);
            Assert.IsFalse(optional.Required);
            Assert.IsNull(optional.Schema.Default);
        }

        [TestMethod]
        public void DefaultValues_Passing_NoParameters_Returns_NothingChanged()
        {
            var operation = new OpenApiOperation { Parameters = null };

            new DefaultValuesFilter().Apply(operation, OperationContext(typeof(PublicController), nameof(PublicController.Act)));

            Assert.IsNull(operation.Parameters);
        }

        #endregion DefaultValuesFilter

        #region SupportedLanguagesFilter

        [TestMethod]
        public void SupportedLanguages_Passing_LocalizationOptions_Returns_AcceptLanguageParameter()
        {
            var services = new ServiceCollection();
            services.Configure<RequestLocalizationOptions>(o =>
            {
                o.DefaultRequestCulture = new RequestCulture("es-ES");
                o.SupportedCultures = new List<CultureInfo> { new("es-ES"), new("en-US") };
            });
            using var provider = services.BuildServiceProvider();
            var existing = new OpenApiParameter { Name = "id" };
            var operation = new OpenApiOperation { Parameters = new List<OpenApiParameter> { existing } };

            new SupportedLanguagesFilter(provider).Apply(operation, OperationContext(typeof(PublicController), nameof(PublicController.Act)));

            Assert.AreSame(existing, operation.Parameters[0]);
            var parameter = operation.Parameters[1];
            Assert.AreEqual("Accept-Language", parameter.Name);
            Assert.AreEqual(ParameterLocation.Header, parameter.In);
            Assert.AreEqual("Supported languages", parameter.Description);
            Assert.IsFalse(parameter.Required);
            Assert.AreEqual("string", parameter.Schema.Type);
            Assert.AreEqual("es-ES", ((OpenApiString)parameter.Schema.Default).Value);
            CollectionAssert.AreEqual(new[] { "es-ES", "en-US" }, parameter.Schema.Enum.Cast<OpenApiString>().Select(x => x.Value).ToArray());
        }

        [TestMethod]
        public void SupportedLanguages_Passing_NoParameters_Returns_ListCreated()
        {
            var operation = new OpenApiOperation { Parameters = null };

            new SupportedLanguagesFilter(new ServiceCollection().BuildServiceProvider()).Apply(operation, OperationContext(typeof(PublicController), nameof(PublicController.Act)));

            Assert.AreEqual("Accept-Language", operation.Parameters!.Single().Name);
        }

        [TestMethod]
        public void SupportedLanguages_Passing_NullOperation_Throws()
        {
            Assert.ThrowsExactly<Kitpymes.Core.Shared.Util.SharedException>(
                () => new SupportedLanguagesFilter(new ServiceCollection().BuildServiceProvider()).Apply(null!, OperationContext(typeof(PublicController), nameof(PublicController.Act))));
        }

        #endregion SupportedLanguagesFilter

        #region ApiExplorerDocumentFilter

        [TestMethod]
        public void ApiExplorer_Passing_Versions_Returns_DefaultWithoutSegmentAndOthersOnlyWithIt()
        {
            var document = Document("/api/v1.0/values", "/api/values", "/api/v2/values", "/api/others");
            var descriptions = new[]
            {
                Description("api/v1.0/values", new ApiVersion(1, 0)),
                Description("api/values", new ApiVersion(1, 0)),
                Description("api/v2/values", new ApiVersion(2, 0)),
                Description("api/others", new ApiVersion(2, 0)),
                Description(null, new ApiVersion(2, 0)),
            };

            ExplorerFilter(new ApiVersion(1, 0)).Apply(document, new DocumentFilterContext(descriptions, null!, null!));

            CollectionAssert.AreEquivalent(new[] { "/api/values", "/api/v2/values" }, document.Paths.Keys.ToArray());
        }

        [TestMethod]
        public void ApiExplorer_Passing_NoDefaultVersion_Returns_DefaultPathsKept()
        {
            var document = Document("/api/v1.0/values");

            new ApiExplorerDocumentFilter(Options.Create(new ApiExplorerOptions { DefaultApiVersion = null! }))
                .Apply(document, new DocumentFilterContext(new[] { Description("api/v1.0/values", null) }, null!, null!));

            Assert.AreEqual(1, document.Paths.Count);
        }

        [TestMethod]
        public void ApiExplorer_Passing_NullContext_Returns_NothingRemoved()
        {
            var document = Document("/api/values");

            ExplorerFilter(new ApiVersion(1, 0)).Apply(document, null!);

            Assert.AreEqual(1, document.Paths.Count);
        }

        #endregion ApiExplorerDocumentFilter

        private static ApiExplorerDocumentFilter ExplorerFilter(ApiVersion defaultVersion)
            => new(Options.Create(new ApiExplorerOptions { DefaultApiVersion = defaultVersion, SubstitutionFormat = "VV" }));

        private static OpenApiDocument Document(params string[] paths)
        {
            var document = new OpenApiDocument { Paths = new OpenApiPaths() };
            foreach (var path in paths)
            {
                document.Paths.Add(path, new OpenApiPathItem());
            }

            return document;
        }

        private static ApiDescription Description(string? relativePath, ApiVersion? version)
        {
            var description = new ApiDescription { RelativePath = relativePath };
            if (version is not null)
            {
                description.Properties[typeof(ApiVersion)] = version;
            }

            return description;
        }

        private static OperationFilterContext OperationContext(Type controller, string action)
            => new(new ApiDescription(), null!, null!, controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance)!);

        public class PublicController
        {
            public void Act()
            {
            }
        }

        [Authorize]
        public class AuthorizedBaseController
        {
        }

        public class DerivedFromAuthorizedController : AuthorizedBaseController
        {
            public void Act()
            {
            }
        }

        public class VirtualAuthorizedController
        {
            [Authorize]
            public virtual void Act()
            {
            }
        }

        public class OverridingController : VirtualAuthorizedController
        {
            public override void Act()
            {
            }
        }
    }
}
