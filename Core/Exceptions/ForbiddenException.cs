using System;

namespace Nexodus_Back.Core.Exceptions;

/// <summary>
/// Exception thrown when an authenticated principal attempts to access or modify a resource they do not own or lack permission for.
/// </summary>
public class ForbiddenException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ForbiddenException"/> class.
    /// </summary>
    /// <param name="message">The error message explaining the permission failure.</param>
    public ForbiddenException(string message) : base(message)
    {
    }
}
