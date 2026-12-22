// -----------------------------------------------------------------------
// <copyright file="ApiSessionContext.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System.Threading;

/// <summary>
/// La sesión de la petición en curso, que sigue el flujo asíncrono.
/// </summary>
internal static class ApiSessionContext
{
    private static readonly AsyncLocal<ApiSessionState?> CurrentState = new ();

    /// <summary>
    /// Obtiene la sesión de la petición en curso, o <c>null</c> fuera de una petición.
    /// </summary>
    public static ApiSessionState? CurrentRequest => CurrentState.Value?.IsRequest == true ? CurrentState.Value : null;

    /// <summary>
    /// Abre la sesión de la petición en curso. Se llama al principio de la petición, en un método asíncrono que
    /// después espera al resto de la tubería: así la sesión llega a todo lo que se ejecuta dentro de la petición,
    /// y al salir del método vuelve la que había.
    /// </summary>
    /// <param name="state">La sesión de la petición.</param>
    public static void BeginRequest(ApiSessionState state)
    {
        state.IsRequest = true;
        CurrentState.Value = state;
    }

    /// <summary>
    /// Marca la sesión como de una petición que ya ha terminado.
    /// </summary>
    /// <param name="state">La sesión de la petición.</param>
    public static void EndRequest(ApiSessionState state) => state.IsRequest = false;
}
