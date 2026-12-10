// -----------------------------------------------------------------------
// <copyright file="IApiSession.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

/// <summary>
/// Sesión de la petición en curso.
/// </summary>
/// <remarks>
/// <para>Se registra con <c>LoadSession</c> en los servicios, con ciclo de vida <i>scoped</i>. Dentro de una petición es la sesión
/// de la petición, también desde un scope hijo (un <c>IServiceScopeFactory.CreateScope()</c> dentro de la petición), y la rellena
/// el middleware de <c>LoadSession</c>. Fuera de una petición, cada scope tiene la suya, vacía: para un trabajo de fondo, crear un
/// scope y escribir en ella.</para>
/// <para>No se inyecta en un singleton: se quedaría con la sesión del momento en que se creó. Un trabajo lanzado desde la
/// petición (<c>Task.Run</c>, un <c>Timer</c>) que obtiene esta sesión de un scope mientras la petición sigue recibe la de la
/// petición; si la obtiene cuando la petición ha terminado, la del scope.</para>
/// <para>Sustituye a la clase estática <see cref="ApiSession"/>, que se elimina en la 3.0.0.</para>
/// </remarks>
public interface IApiSession
{
    /// <summary>
    /// Obtiene o establece la clave de la sesión: una distinta en cada petición con token.
    /// </summary>
    string? Key { get; set; }

    /// <summary>
    /// Obtiene o establece un valor que indica si la petición trae un token <c>Bearer</c> con el usuario de la sesión.
    /// </summary>
    bool IsAuthenticated { get; set; }

    /// <summary>
    /// Obtiene o establece el usuario de la petición.
    /// </summary>
    UserSession? User { get; set; }

    /// <summary>
    /// Obtiene o establece el inquilino de la petición, por su subdominio.
    /// </summary>
    TenantSession? Tenant { get; set; }

    /// <summary>
    /// Obtiene un valor que indica si la aplicación corre en el entorno Development.
    /// </summary>
    bool IsDevelopment { get; }

    /// <summary>
    /// Obtiene un valor que indica si la aplicación está habilitada para inquilinos.
    /// </summary>
    bool IsMultitenancy { get; }
}
