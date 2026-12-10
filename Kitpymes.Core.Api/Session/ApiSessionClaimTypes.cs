// -----------------------------------------------------------------------
// <copyright file="ApiSessionClaimTypes.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

/// <summary>
/// Tipos de claim que lee la sesión.
/// </summary>
public static class ApiSessionClaimTypes
{
    /// <summary>
    /// Tipo de la claim con el usuario de la sesión (<see cref="UserSession"/> en JSON).
    /// </summary>
    public const string User = "1748ddfd-88d0-41d2-b295-2f2893833d5a";
}
