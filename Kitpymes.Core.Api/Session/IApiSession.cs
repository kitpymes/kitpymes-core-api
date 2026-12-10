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
/// <para>Se registra con <c>LoadSession</c> en los servicios, con ciclo de vida <i>scoped</i>: cada petición tiene la suya y la rellena el middleware de <c>LoadSession</c>.</para>
/// <para>Sustituye a la clase estática <see cref="ApiSession"/>, que se elimina en la 3.0.0.</para>
/// </remarks>
public interface IApiSession
{
    /// <summary>
    /// Obtiene la clave de la sesión: una distinta en cada petición con token.
    /// </summary>
    string? Key { get; }

    /// <summary>
    /// Obtiene un valor que indica si la petición trae un token <c>Bearer</c> con el usuario de la sesión.
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Obtiene el usuario de la petición.
    /// </summary>
    UserSession? User { get; }

    /// <summary>
    /// Obtiene el inquilino de la petición, por su subdominio.
    /// </summary>
    TenantSession? Tenant { get; }

    /// <summary>
    /// Obtiene un valor que indica si la aplicación corre en el entorno Development.
    /// </summary>
    bool IsDevelopment { get; }

    /// <summary>
    /// Obtiene un valor que indica si la aplicación está habilitada para inquilinos.
    /// </summary>
    bool IsMultitenancy { get; }
}
