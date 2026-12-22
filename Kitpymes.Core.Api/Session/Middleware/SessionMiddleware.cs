// -----------------------------------------------------------------------
// <copyright file="SessionMiddleware.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.Session.Middleware;

using System;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Kitpymes.Core.Api.ApiSession;
using Kitpymes.Core.Api.ApiSession.Settings;
using Kitpymes.Core.Shared.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

/*
    Clase del middlware SessionMiddleware
    Valida y carga los datos del usuario logueado
*/

/// <summary>
/// Clase del middlware <c>SessionMiddleware</c>.
/// Valida y carga los datos del usuario logueado.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las validaciones y la forma en que se cargan en sesión los datos del usuario logueado.</para>
/// </remarks>
/// <remarks>
/// Inicializa una nueva instancia de la clase <see cref="SessionMiddleware"/>.
/// </remarks>
/// <param name="requestDelegate">Una función que puede procesar una solicitud HTTP.</param>
public class SessionMiddleware(RequestDelegate requestDelegate)
{
    private RequestDelegate RequestDelegate => requestDelegate;

    /// <summary>
    /// Valida y carga los datos del usuario logueado.
    /// </summary>
    /// <param name="httpContext">Encapsula toda la información específica de una solicitud HTTP.</param>
    /// <returns>Task.</returns>
    public async Task InvokeAsync(HttpContext httpContext)
    {
        // La abre LoadSession al principio de la tubería: lo que haya escrito un middleware anterior se queda.
        var session = httpContext.RequestServices.GetRequiredService<IApiSession>();

        var settings = (SessionSettings)httpContext.RequestServices.ToRequiredService(typeof(SessionSettings));

        if (settings?.IsMultitenancy == true)
        {
            var subdomain = httpContext.Request.ToSubdomain();

            if (!subdomain.ToIsNullOrEmpty())
            {
                session.Tenant = settings.Tenants?.FirstOrDefault(x => x.IsActive && x.Subdomain?.ToLower() == subdomain);
            }
        }

        // Quién es el usuario lo dice la autenticación, no la cabecera: con un token que no vale, la petición sigue sin usuario.
        var user = GetUser(httpContext.User);

        if (user is not null)
        {
            // Si la tubería se vuelve a ejecutar en la misma petición (manejador de errores), la clave no cambia.
            session.Key ??= Guid.NewGuid().ToSecuencial().ToString();
            session.IsAuthenticated = true;
            session.User = user;
        }

        await RequestDelegate(httpContext).ConfigureAwait(false);
    }

    private static UserSession? GetUser(ClaimsPrincipal principal)
    {
        // Una petición puede traer varias identidades, y sólo valen las que ha dado por buenas la autenticación: la claim tiene
        // que venir en una de ellas.
        var identity = principal.Identities.FirstOrDefault(x => x.IsAuthenticated && x.HasClaim(claim => claim.Type == ApiSessionClaimTypes.User));

        if (identity is null)
        {
            return null;
        }

        try
        {
            return new ClaimsPrincipal(identity).ToGet<UserSession>(ApiSessionClaimTypes.User);
        }
        catch (JsonException)
        {
            // Una claim que no es un UserSession en JSON no es un usuario: la petición sigue sin sesión, y si la ruta la
            // necesita, la deniega la autorización.
            return null;
        }
    }
}
