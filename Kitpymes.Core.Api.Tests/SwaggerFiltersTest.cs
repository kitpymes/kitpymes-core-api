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
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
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
        public void StatusCodes_Passing_500AlreadyThere_Returns_ItKept()
        {
            var operation = new OpenApiOperation { Responses = new OpenApiResponses { ["500"] = new OpenApiResponse { Description = "Propia" } } };

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(PublicController), nameof(PublicController.Act)));

            Assert.AreEqual("Propia", operation.Responses["500"].Description);
        }

        [TestMethod]
        public void StatusCodes_Passing_AllowAnonymous_Returns_No401()
        {
            var operation = new OpenApiOperation();

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(AnonymousActionController), nameof(AnonymousActionController.Act)));

            Assert.IsFalse(operation.Responses.ContainsKey("401"), "Una acción con [AllowAnonymous] sale con 401.");
        }

        [TestMethod]
        public void StatusCodes_Passing_AllowAnonymousOnController_Returns_No401()
        {
            var operation = new OpenApiOperation();

            new StatusCodesFilter().Apply(operation, OperationContext(typeof(AnonymousController), nameof(AnonymousController.Act)));

            Assert.IsFalse(operation.Responses.ContainsKey("401"), "Un controlador con [AllowAnonymous] sale con 401.");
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
        public void ApiExplorer_Passing_ActionWithBothRoutes_Returns_DefaultWithoutVersionAndOthersWithIt()
        {
            var act = Action(nameof(PublicController.Act));
            var other = Action(nameof(PublicController.Other));
            var document = Document("/api/values", "/api/v1/values", "/v2/things", "/things");
            var descriptions = new[]
            {
                Description("api/values", new ApiVersion(1, 0), act, "api/values"),
                Description("api/v1/values", new ApiVersion(1, 0), act, "api/v{version:apiVersion}/values"),
                Description("v2/things", new ApiVersion(2, 0), other, "v{version:apiVersion}/things"),
                Description("things", new ApiVersion(2, 0), other, "things"),
            };

            ExplorerFilter(new ApiVersion(1, 0)).Apply(document, new DocumentFilterContext(descriptions, null!, null!));

            CollectionAssert.AreEquivalent(new[] { "/api/values", "/v2/things" }, document.Paths.Keys.ToArray());
        }

        [TestMethod]
        public void ApiExplorer_Passing_ActionWithOneRoute_Returns_ItKept()
        {
            var document = Document("/api/v1/values", "/things", "/health");
            var descriptions = new[]
            {
                // La única ruta de una acción de la versión por defecto lleva la versión, y la de otra versión, no.
                Description("api/v1/values", new ApiVersion(1, 0), Action(nameof(PublicController.Act)), "api/v{version:apiVersion}/values"),
                Description("things", new ApiVersion(2, 0), Action(nameof(PublicController.Other)), "things"),
                Description("health", new ApiVersion(2, 0)),
                Description(null, new ApiVersion(2, 0)),
            };

            ExplorerFilter(new ApiVersion(1, 0)).Apply(document, new DocumentFilterContext(descriptions, null!, null!));

            Assert.AreEqual(3, document.Paths.Count, string.Join(" ", document.Paths.Keys));
        }

        [TestMethod]
        public void ApiExplorer_Passing_PathWithAnotherVerbNotRepeated_Returns_PathKept()
        {
            var act = Action(nameof(PublicController.Act));
            var document = Document("/values", "/v1/values");
            document.Paths["/values"].Operations.Add(OperationType.Get, new OpenApiOperation());
            document.Paths["/v1/values"].Operations.Add(OperationType.Get, new OpenApiOperation());
            document.Paths["/v1/values"].Operations.Add(OperationType.Post, new OpenApiOperation());
            var descriptions = new[]
            {
                Description("values", new ApiVersion(1, 0), act, "values", "GET"),
                Description("v1/values", new ApiVersion(1, 0), act, "v{version:apiVersion}/values", "GET"),
                Description("v1/values", new ApiVersion(1, 0), Action(nameof(PublicController.Other)), "v{version:apiVersion}/values", "POST"),
            };

            ExplorerFilter(new ApiVersion(1, 0)).Apply(document, new DocumentFilterContext(descriptions, null!, null!));

            Assert.AreEqual(2, document.Paths.Count, string.Join(" ", document.Paths.Keys));
            CollectionAssert.AreEqual(new[] { OperationType.Post }, document.Paths["/v1/values"].Operations.Keys.ToArray(), "Queda el verbo que ya está en la otra ruta.");
        }

        [TestMethod]
        public void ApiExplorer_Passing_ActionWithTwoDifferentRoutes_Returns_BothKept()
        {
            var act = Action(nameof(PublicController.Act));
            var document = Document("/v1/orders", "/legacy-orders", "/v2/orders");
            var descriptions = new[]
            {
                Description("v1/orders", new ApiVersion(1, 0), act, "v{version:apiVersion}/orders"),
                Description("legacy-orders", new ApiVersion(1, 0), act, "legacy-orders"),
                Description("v2/orders", new ApiVersion(2, 0), act, "v{version:apiVersion}/orders"),
                Description("legacy-orders", new ApiVersion(2, 0), act, "legacy-orders"),
            };

            ExplorerFilter(new ApiVersion(1, 0)).Apply(document, new DocumentFilterContext(descriptions, null!, null!));

            Assert.AreEqual(3, document.Paths.Count, string.Join(" ", document.Paths.Keys));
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

        private static ApiDescription Description(string? relativePath, ApiVersion? version, MethodInfo? action = null, string? template = null, string httpMethod = "GET")
        {
            var description = new ApiDescription { RelativePath = relativePath, HttpMethod = httpMethod };
            if (action is not null)
            {
                description.ActionDescriptor = new ControllerActionDescriptor { MethodInfo = action, AttributeRouteInfo = new AttributeRouteInfo { Template = template } };
            }

            if (version is not null)
            {
                description.Properties[typeof(ApiVersion)] = version;
            }

            return description;
        }

        private static MethodInfo Action(string name) => typeof(PublicController).GetMethod(name, BindingFlags.Public | BindingFlags.Instance)!;

        private static OperationFilterContext OperationContext(Type controller, string action)
            => new(new ApiDescription(), null!, null!, controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance)!);

        public class PublicController
        {
            public void Act()
            {
            }

            public void Other()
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

        public class AnonymousActionController : AuthorizedBaseController
        {
            [AllowAnonymous]
            public void Act()
            {
            }
        }

        [AllowAnonymous]
        public class AnonymousController
        {
            [Authorize]
            public void Act()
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
