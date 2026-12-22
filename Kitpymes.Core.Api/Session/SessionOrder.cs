// -----------------------------------------------------------------------
// <copyright file="SessionOrder.cs" company="Kitpymes">
// Copyright (c) Kitpymes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project docs folder for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace Kitpymes.Core.Api.ApiSession;

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;

/// <summary>
/// Comprueba al arrancar que <c>LoadSession</c> no va sólo delante de <c>UseAuthentication</c>: la sesión no tendría el usuario que autentica.
/// </summary>
/// <remarks>
/// <para>ASP.NET Core apunta en las propiedades de la aplicación que se ha llamado a <c>UseAuthentication</c>. WebApplication apunta
/// lo mismo cuando la añade por su cuenta delante de todo, así que hay que mirar antes de que lo haga: <see cref="Verify"/> se
/// llama antes y después de configurar la tubería, y olvida lo que ya ha mirado.</para>
/// <para>No ve un <c>LoadSession</c> en una rama con <c>UseAuthentication</c> fuera y detrás, si la rama ya tiene su copia de las
/// propiedades: con WebApplication, siempre; sin ella, en cuanto la rama escribe alguna (<c>UseRouting</c>).</para>
/// </remarks>
internal sealed class SessionOrder
{
    // Es de ASP.NET Core y no es pública: si cambia, dejaría de avisar, y lo dirían los tests.
    private const string AuthenticationKey = "__AuthenticationMiddlewareSet";

    private readonly List<IDictionary<string, object?>> beforeAuthentication = new ();

    private bool isAfterAuthentication;

    /// <summary>
    /// Apunta dónde se ha llamado a <c>LoadSession</c>.
    /// </summary>
    /// <param name="application">La aplicación, o la rama, en la que se ha llamado.</param>
    public void Add(IApplicationBuilder application)
    {
        if (application.Properties.ContainsKey(AuthenticationKey))
        {
            isAfterAuthentication = true;
        }
        else
        {
            beforeAuthentication.Add(application.Properties);
        }
    }

    /// <summary>
    /// Lanza si después de <c>LoadSession</c> se llamó a <c>UseAuthentication</c> y no hay otro <c>LoadSession</c> detrás.
    /// </summary>
    /// <exception cref="InvalidOperationException">Si el orden es el equivocado.</exception>
    public void Verify()
    {
        if (!isAfterAuthentication && beforeAuthentication.Any(properties => properties.ContainsKey(AuthenticationKey)))
        {
            throw new InvalidOperationException(
                "LoadSession va delante de UseAuthentication: la sesión no tendría el usuario que autentica. Llama a application.LoadSession() después de UseAuthentication(). Si también hace falta delante (para el inquilino, o por una autenticación propia), llámalo en los dos sitios.");
        }

        beforeAuthentication.Clear();
    }
}
