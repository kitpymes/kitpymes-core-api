// -----------------------------------------------------------------------
// <copyright file="YamlDocumentFilter.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.Swagger.Filters;

using System;
using System.IO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Extensions;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>
/// Filtro para la documentación Yaml: deja una copia del documento en <c>swagger.yaml</c>, en la raíz del contenido.
/// </summary>
/// <remarks>
/// Inicializa una nueva instancia de la clase <see cref="YamlDocumentFilter"/>.
/// </remarks>
/// <param name="hostingEnvironment">Proporciona información sobre el entorno de alojamiento web que se ejecuta una aplicación.</param>
public sealed class YamlDocumentFilter(IWebHostEnvironment hostingEnvironment)
    : IDocumentFilter
{
    private IWebHostEnvironment HostingEnvironment => hostingEnvironment;

    /// <inheritdoc/>
    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        try
        {
            // El escritor de OpenAPI da un documento válido: con "openapi", "$ref" y los textos tal cual.
            var yaml = swaggerDoc.SerializeAsYaml(OpenApiSpecVersion.OpenApi3_0);

            var file = Path.Combine(HostingEnvironment.ContentRootPath, "swagger.yaml");

            // Se escribe en otro fichero y se cambia de nombre: dos peticiones a la vez no dejan un fichero a medias.
            var temporary = $"{file}.{Guid.NewGuid():N}.tmp";

            try
            {
                File.WriteAllText(temporary, yaml);

                File.Move(temporary, file, true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }
#pragma warning disable CA1031 // La copia en yaml no debe tumbar la petición de Swagger (p. ej., sin permiso de escritura).
        catch (Exception e)
#pragma warning restore CA1031
        {
            // Sólo el tipo: el mensaje de una excepción de E/S lleva rutas del servidor.
            Console.Error.WriteLine($"No se ha podido escribir swagger.yaml: {e.GetType().FullName}");
        }
    }
}
