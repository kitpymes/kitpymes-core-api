// -----------------------------------------------------------------------
// <copyright file="ApiExplorerDocumentFilter.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------
namespace Kitpymes.Core.Api;

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>
/// Quita del documento las rutas repetidas de una acción que se publica con la versión en la ruta y sin ella: en la
/// versión por defecto queda la ruta sin versión, y en las demás, la que la lleva. Las demás rutas de la acción se quedan.
/// </summary>
public class ApiExplorerDocumentFilter : IDocumentFilter
{
    /// <summary>
    /// Inicializa una nueva instancia de la clase <see cref="ApiExplorerDocumentFilter"/>.
    /// </summary>
    /// <param name="options">Configuración del ApiExplorer.</param>
    public ApiExplorerDocumentFilter(IOptions<ApiExplorerOptions> options)
    => ApiExplorerOptions = options?.Value;

    private ApiExplorerOptions? ApiExplorerOptions { get; }

    /// <inheritdoc/>
    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        if (swaggerDoc?.Paths is null || context?.ApiDescriptions is null)
        {
            return;
        }

        var descriptions = context.ApiDescriptions.Where(x => !string.IsNullOrWhiteSpace(x.RelativePath)).ToList();
        var routes = descriptions.ToLookup(GetRoute);

        foreach (var description in descriptions.Where(x => IsRepeated(x, routes[GetRoute(x)])))
        {
            var path = "/" + description.RelativePath;

            if (!swaggerDoc.Paths.TryGetValue(path, out var item))
            {
                continue;
            }

            // Se quita el verbo repetido, y la ruta sólo si no le queda ninguno.
            if (Enum.TryParse<OperationType>(description.HttpMethod, true, out var verb))
            {
                item.Operations.Remove(verb);
            }

            if (item.Operations.Count == 0)
            {
                swaggerDoc.Paths.Remove(path);
            }
        }
    }

    // La misma acción, con el mismo verbo y la misma ruta salvo la versión: otra ruta de la misma acción no es una repetición.
    private static (object? Action, string? HttpMethod, string Route) GetRoute(ApiDescription description)
        => ((description.ActionDescriptor as ControllerActionDescriptor)?.MethodInfo ?? (object?)description.ActionDescriptor,
            description.HttpMethod,
            string.Join('/', GetSegments(description).Where(x => !IsVersion(x))).ToUpperInvariant());

    private static string[] GetSegments(ApiDescription description)
        => description.ActionDescriptor?.AttributeRouteInfo?.Template?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();

    private static bool IsVersion(string segment) => segment.Contains(":apiVersion", StringComparison.OrdinalIgnoreCase);

    private static bool HasVersion(ApiDescription description) => GetSegments(description).Any(IsVersion);

    private bool IsRepeated(ApiDescription description, IEnumerable<ApiDescription> sameRoute)
    {
        var isDefaultVersion = description.GetApiVersion() == ApiExplorerOptions?.DefaultApiVersion;
        var hasVersion = HasVersion(description);

        return hasVersion == isDefaultVersion && sameRoute.Any(x => HasVersion(x) != hasVersion);
    }
}
