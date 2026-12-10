// -----------------------------------------------------------------------
// <copyright file="ApiSessionState.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

/// <summary>
/// Los datos de una sesión: la de una petición o la de un flujo de fondo.
/// </summary>
internal sealed class ApiSessionState : IApiSession
{
    /// <inheritdoc/>
    public string? Key { get; set; }

    /// <inheritdoc/>
    public bool IsAuthenticated { get; set; }

    /// <inheritdoc/>
    public UserSession? User { get; set; }

    /// <inheritdoc/>
    public TenantSession? Tenant { get; set; }

    /// <inheritdoc/>
    public bool IsDevelopment { get; set; }

    /// <inheritdoc/>
    public bool IsMultitenancy { get; set; }

    /// <summary>
    /// Obtiene o establece un valor que indica si es la sesión de una petición.
    /// </summary>
    public bool IsRequest { get; set; }

    /// <summary>
    /// Borra los datos de la petición.
    /// </summary>
    public void ClearRequestValues()
    {
        Key = null;
        IsAuthenticated = false;
        User = null;
        Tenant = null;
    }
}
