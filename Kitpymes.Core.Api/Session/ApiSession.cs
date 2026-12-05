// -----------------------------------------------------------------------
// <copyright file="ApiSession.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System;
using System.Threading;

/// <summary>
/// Propiedades de la sesión de la aplicación.
/// </summary>
/// <remarks>
/// <para><see cref="Key"/>, <see cref="IsAutenticated"/>, <see cref="User"/> y <see cref="Tenant"/> son de cada petición:
/// <c>LoadSession</c> abre una sesión nueva al empezar cada una, y lo que se lee o se escribe dentro de la petición
/// (y de lo que se llame desde ella) es sólo suyo. Fuera de una petición, son de una sesión común al proceso.</para>
/// <para><see cref="IsDevelopment"/> e <see cref="IsMultitenancy"/> son de la aplicación, comunes a todas las peticiones.</para>
/// </remarks>
public abstract class ApiSession
{
    /// <summary>
    /// Obtiene un valor para obtener el claim de usuario.
    /// </summary>
    public const string UserClaimType = "1748ddfd-88d0-41d2-b295-2f2893833d5a";

    private static readonly AsyncLocal<RequestSession?> CurrentRequest = new ();

    private static readonly RequestSession OutsideRequest = new ();

    /// <summary>
    /// Obtiene o establece un valor que indica la clave de la sesión.
    /// </summary>
    public static string? Key
    {
        get => Current.Key;
        set => Current.Key = value;
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si es ambiente de desarrollo.
    /// </summary>
    public static bool IsDevelopment { get; set; } = true;

    /// <summary>
    /// Obtiene o establece un valor que indica si existe un usuario autenticado.
    /// </summary>
    public static bool IsAutenticated
    {
        get => Current.IsAutenticated;
        set => Current.IsAutenticated = value;
    }

    /// <summary>
    /// Obtiene o establece un valor que indica si la acplicación esta habilitado para inquilinos.
    /// </summary>
    public static bool IsMultitenancy { get; set; } = false;

    /// <summary>
    /// Obtiene o establece el usuario.
    /// </summary>
    public static UserSession? User
    {
        get => Current.User;
        set => Current.User = value;
    }

    /// <summary>
    /// Obtiene o establece el inquilino.
    /// </summary>
    public static TenantSession? Tenant
    {
        get => Current.Tenant;
        set => Current.Tenant = value;
    }

    private static RequestSession Current => CurrentRequest.Value ?? OutsideRequest;

    /// <summary>
    /// Reinicia los valores de sesion.
    /// </summary>
    public static void Clear()
    {
        Key = null;
        IsDevelopment = false;
        IsAutenticated = false;
        IsMultitenancy = false;
        User = null;
        Tenant = null;
    }

    /// <summary>
    /// Abre una sesión vacía para la petición en curso. Se llama al principio de la petición, en un método
    /// asíncrono que después espera al resto de la tubería: así la sesión llega a todo lo que se ejecuta
    /// dentro de la petición, y al salir del método vuelve la que había.
    /// </summary>
    internal static void BeginRequest() => CurrentRequest.Value = new RequestSession();

    private sealed class RequestSession
    {
        public string? Key { get; set; }

        public bool IsAutenticated { get; set; }

        public UserSession? User { get; set; }

        public TenantSession? Tenant { get; set; }
    }
}
