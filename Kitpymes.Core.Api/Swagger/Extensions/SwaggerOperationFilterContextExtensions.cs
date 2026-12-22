// -----------------------------------------------------------------------
// <copyright file="SwaggerOperationFilterContextExtensions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.Swagger.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Microsoft.AspNetCore.Authorization;
    using Swashbuckle.AspNetCore.SwaggerGen;

    /// <summary>
    /// Extensión de los filtros del contexto.
    /// </summary>
    public static class SwaggerOperationFilterContextExtensions
    {
        /// <summary>
        /// Obtiene el atributo de un controlador o acción.
        /// </summary>
        /// <typeparam name="TAttribute">Tipo de atributo.</typeparam>
        /// <param name="context">Contexto del filtro de operacion.</param>
        /// <returns>IEnumerable{TAttribute}.</returns>
        public static IEnumerable<TAttribute>? GetControllerAndActionAttributes<TAttribute>(this OperationFilterContext context)
            where TAttribute : Attribute
        {
            var controllerAttributes = context?.MethodInfo.DeclaringType?.GetTypeInfo().GetCustomAttributes<TAttribute>();

            var actionAttributes = context?.MethodInfo.GetCustomAttributes<TAttribute>();

            if (actionAttributes is null)
            {
                return null;
            }

            return controllerAttributes?.Concat(actionAttributes);
        }

        /// <summary>
        /// Obtiene los <c>[Authorize]</c> que obligan a tener usuario: los de la acción y los de su controlador, también si
        /// la acción es heredada. Ninguno si uno de los dos lleva <c>[AllowAnonymous]</c>, que manda sobre ellos.
        /// </summary>
        /// <param name="context">El contexto de la operación.</param>
        /// <returns>Los atributos.</returns>
        internal static IReadOnlyCollection<AuthorizeAttribute> GetEffectiveAuthorize(this OperationFilterContext? context)
        {
            // Los metadatos traen los del controlador que se ejecuta, que puede no ser el que declara la acción.
            var attributes = (context?.ApiDescription?.ActionDescriptor?.EndpointMetadata ?? Array.Empty<object>())
                .Concat(context?.MethodInfo?.GetCustomAttributes(true) ?? Array.Empty<object>())
                .Concat(context?.MethodInfo?.DeclaringType?.GetCustomAttributes(true) ?? Array.Empty<object>())
                .ToList();

            return attributes.OfType<IAllowAnonymous>().Any()
                ? Array.Empty<AuthorizeAttribute>()
                : attributes.OfType<AuthorizeAttribute>().ToList();
        }
    }
}
