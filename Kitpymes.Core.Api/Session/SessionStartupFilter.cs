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
/// Abre la sesión de cada petición al principio de la tubería, antes de cualquier middleware de la aplicación.
/// </summary>
internal sealed class SessionStartupFilter : IStartupFilter
{
    /// <inheritdoc/>
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => application =>
    {
        // Un método asíncrono que espera al resto: la sesión llega a todo lo de después y al salir vuelve la que había.
        application.Use(async (httpContext, nextMiddleware) =>
        {
            ApiSessionContext.BeginRequest(httpContext.RequestServices.GetRequiredService<ApiSessionState>());

            await nextMiddleware(httpContext).ConfigureAwait(false);
        });

        next(application);
    };
}
