// -----------------------------------------------------------------------
// <copyright file="SessionStartupFilter.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Abre la sesión de cada petición al principio de la tubería, antes de cualquier middleware de la aplicación, y comprueba el
/// orden de <c>LoadSession</c>.
/// </summary>
internal sealed class SessionStartupFilter(SessionOrder order)
    : IStartupFilter
{
    /// <inheritdoc/>
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => application =>
    {
        // Un método asíncrono que espera al resto: la sesión llega a todo lo de después y al salir vuelve la que había.
        application.Use(async (httpContext, nextMiddleware) =>
        {
            var session = httpContext.RequestServices.GetRequiredService<ApiSessionState>();
            ApiSessionContext.BeginRequest(session);

            try
            {
                await nextMiddleware(httpContext).ConfigureAwait(false);
            }
            finally
            {
                // Lo que se lanzó desde la petición (Task.Run, un Timer) se queda con esta sesión; los scopes que cree
                // después de que acabe la petición ya no la reciben como IApiSession.
                ApiSessionContext.EndRequest(session);
            }
        });

        // Con WebApplication, la aplicación ya ha montado su tubería y next añade la autenticación si falta: se mira antes. Con
        // una clase Startup o Configure, la monta next: se mira después.
        order.Verify();
        next(application);
        order.Verify();
    };
}
