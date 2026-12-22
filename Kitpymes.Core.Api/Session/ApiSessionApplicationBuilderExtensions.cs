// -----------------------------------------------------------------------
// <copyright file="ApiSessionApplicationBuilderExtensions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System;
using Kitpymes.Core.Api.ApiSession.Settings;
using Kitpymes.Core.Api.Session.Middleware;
using Kitpymes.Core.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

/*
    Clase de extensión ApiSessionApplicationBuilderExtensions
    Contiene las extensiones para la sesión del usuario
*/

/// <summary>
/// Clase de extensión <c>ApiSessionApplicationBuilderExtensions</c>.
/// Contiene las extensiones para la configuración de la sesión del usuario.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las extensiones para la sesión del usuario.</para>
/// </remarks>
public static class ApiSessionApplicationBuilderExtensions
{
    /// <summary>
    /// Carga el middlware que rellena la sesión de la petición con el inquilino y el usuario. Va después de la autenticación.
    /// </summary>
    /// <remarks>
    /// <para>Con varios esquemas de autenticación, si alguna acción o política elige el suyo, va después de
    /// <c>UseAuthorization</c>: es quien autentica con ese esquema, y antes la sesión tendría el usuario del esquema por
    /// defecto. A cambio, los manejadores de autorización no ven la sesión.</para>
    /// <para>Delante de <c>UseAuthentication</c>, la aplicación no arranca (InvalidOperationException), salvo que se llame también
    /// detrás.</para>
    /// </remarks>
    /// <param name="application">Define una clase que proporciona los mecanismos para configurar la solicitud de una aplicación.</param>
    /// <returns>IApplicationBuilder.</returns>
    /// <exception cref="InvalidOperationException">Si la sesión está habilitada y no se llamó a <c>LoadSession</c> en los servicios.</exception>
    public static IApplicationBuilder LoadSession(this IApplicationBuilder application)
    {
        var settings = application.ToService<SessionSettings>();

        if (settings?.Enabled == true)
        {
            if (application.ApplicationServices.GetService<IServiceProviderIsService>()?.IsService(typeof(IApiSession)) != true)
            {
                throw new InvalidOperationException("La sesión está habilitada, pero falta IApiSession: llama a LoadSession también en los servicios.");
            }

            application.ApplicationServices.GetService<SessionOrder>()?.Add(application);
            application.UseMiddleware<SessionMiddleware>();
        }

        return application;
    }
}
