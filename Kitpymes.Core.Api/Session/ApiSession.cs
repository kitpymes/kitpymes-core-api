// -----------------------------------------------------------------------
// <copyright file="ApiSession.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System;
using System.ComponentModel;

/// <summary>
/// Propiedades de la sesión de la aplicación.
/// </summary>
/// <remarks>
/// <para>Obsoleta: usa <see cref="IApiSession"/>, que se inyecta y es de cada petición. Se elimina en la 3.0.0.</para>
/// <para><see cref="Key"/>, <see cref="IsAutenticated"/>, <see cref="User"/> y <see cref="Tenant"/> son de cada flujo asíncrono:
/// <c>LoadSession</c> abre una sesión nueva al empezar cada petición, al principio de la tubería, y lo que se lee o se escribe
/// dentro de la petición (y de lo que se llame desde ella) es sólo suyo, el mismo objeto que <see cref="IApiSession"/>. Fuera de
/// una petición, un flujo tiene la suya desde que escribe en ella, y la comparte (el mismo objeto) con lo que arranque después desde él.</para>
/// <para><see cref="IsDevelopment"/> e <see cref="IsMultitenancy"/> son de la aplicación, comunes a todo el proceso: se fijan al arrancar.</para>
/// </remarks>
[Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class ApiSession
{
    /// <summary>
    /// Obtiene un valor para obtener el claim de usuario.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public const string UserClaimType = ApiSessionClaimTypes.User;

    /// <summary>
    /// Obtiene o establece un valor que indica la clave de la sesión.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static string? Key
    {
        get => ApiSessionContext.Current?.Key;
        set => ApiSessionContext.Writable.Key = value;
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si es ambiente de desarrollo.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static bool IsDevelopment { get; set; } = true;

    /// <summary>
    /// Obtiene o establece un valor que indica si existe un usuario autenticado.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static bool IsAutenticated
    {
        get => ApiSessionContext.Current?.IsAuthenticated ?? false;
        set => ApiSessionContext.Writable.IsAuthenticated = value;
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si la acplicación esta habilitado para inquilinos.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static bool IsMultitenancy { get; set; } = false;

    /// <summary>
    /// Obtiene o establece el usuario.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static UserSession? User
    {
        get => ApiSessionContext.Current?.User;
        set => ApiSessionContext.Writable.User = value;
    }

    /// <summary>
    /// Obtiene o establece el inquilino.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static TenantSession? Tenant
    {
        get => ApiSessionContext.Current?.Tenant;
        set => ApiSessionContext.Writable.Tenant = value;
    }

    /// <summary>
    /// Reinicia los valores de la sesión del flujo en curso: <see cref="Key"/>, <see cref="IsAutenticated"/>,
    /// <see cref="User"/> y <see cref="Tenant"/>. <see cref="IsDevelopment"/> e <see cref="IsMultitenancy"/>,
    /// que son de la aplicación, no cambian.
    /// </summary>
    [Obsolete("Usa IApiSession; se elimina en la 3.0.0.", DiagnosticId = "KPY0013")]
    public static void Clear() => ApiSessionContext.Current?.ClearRequestValues();
}
