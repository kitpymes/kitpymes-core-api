// -----------------------------------------------------------------------
// <copyright file="ApiSessionServiceCollectionExtensions.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System;
using Kitpymes.Core.Api.ApiSession.Settings;
using Kitpymes.Core.Shared.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

/*
    Clase de extensión ApiSessionServiceCollectionExtensions
    Contiene las extensiones para los servicios de la sesión del usuario
*/

/// <summary>
/// Clase de extensión <c>ApiSessionServiceCollectionExtensions</c>.
/// Contiene las extensiones para los servicios de la sesión del usuario.
/// </summary>
/// <remarks>
/// <para>En esta clase se pueden agregar todas las extensiones para la sesión del usuario.</para>
/// </remarks>
public static class ApiSessionServiceCollectionExtensions
{
    /// <summary>
    /// Carga el servicio de sesión.
    /// </summary>
    /// <param name="services">Colección de servicios.</param>
    /// <param name="sessionOptions">Configuración del servicio de sesión.</param>
    /// <returns>IServiceCollection.</returns>
    public static IServiceCollection LoadSession(this IServiceCollection services, Action<SessionOptions> sessionOptions)
    {
        var sessionSettings = sessionOptions.ToConfigureOrDefault().SessionSettings;

        services.LoadSession(sessionSettings);

        return services;
    }

    /// <summary>
    /// Carga el servicio de sesión con la configuración del appsettings.
    /// </summary>
    /// <param name="services">Colección de servicios.</param>
    /// <returns>IServiceCollection.</returns>
    public static IServiceCollection LoadSession(this IServiceCollection services)
    {
        var sessionSettings = services.ToSettings<SessionSettings>();

        services.LoadSession(sessionSettings);

        return services;
    }

    /// <summary>
    /// Carga el servicio de sesión con la configuración indicada.
    /// </summary>
    /// <remarks>
    /// Si está habilitada, registra <see cref="IApiSession"/> (<i>scoped</i>: la sesión de cada petición) y abre esa sesión
    /// al principio de la tubería, antes de cualquier middleware de la aplicación. El middleware de <c>LoadSession</c>
    /// de la aplicación la rellena con el inquilino y el usuario.
    /// </remarks>
    /// <param name="services">Colección de servicios.</param>
    /// <param name="sessionSettings">Configuración del servicio de sesión.</param>
    /// <returns>IServiceCollection.</returns>
    public static IServiceCollection LoadSession(this IServiceCollection services, SessionSettings? sessionSettings)
    {
        if (sessionSettings?.Enabled == true)
        {
            var isMultitenancy = sessionSettings.IsMultitenancy == true;

#pragma warning disable KPY0013 // La clase obsoleta sigue funcionando hasta la 3.0.0: lo de la aplicación se fija al arrancar.
            ApiSession.IsMultitenancy = isMultitenancy;
#pragma warning restore KPY0013

            services.TryAddSingleton(sessionSettings);
            services.TryAddScoped(serviceProvider => new ApiSessionState
            {
                IsDevelopment = serviceProvider.ToIsDevelopment(),
                IsMultitenancy = serviceProvider.GetRequiredService<SessionSettings>().IsMultitenancy == true,
            });

            // Dentro de una petición, la de la petición también desde un scope hijo; fuera, la del scope.
            services.TryAddScoped<IApiSession>(serviceProvider => ApiSessionContext.CurrentRequest ?? serviceProvider.GetRequiredService<ApiSessionState>());
            services.TryAddEnumerable(ServiceDescriptor.Transient<IStartupFilter, SessionStartupFilter>());
        }

        return services;
    }
}