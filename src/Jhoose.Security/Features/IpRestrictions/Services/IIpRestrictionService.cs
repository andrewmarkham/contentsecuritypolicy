using System;
using System.Collections.Generic;
using System.Net;

using Jhoose.Security.Features.IpRestrictions.Models;

namespace Jhoose.Security.Features.IpRestrictions.Services;

/// <summary>
/// Determines whether a client IP address is allowed to access a given site under the IP restriction allow-list.
/// </summary>
public interface IIpRestrictionService
{
    /// <summary>
    /// Returns true if IP restrictions are disabled for the site, or the client IP matches an entry
    /// on the effective allow-list (global entries union'd with entries scoped to this site).
    /// </summary>
    bool IsAllowed(string siteId, IPAddress clientIp);

    /// <summary>
    /// Returns true if an entry on the site's effective allow-list (global entries plus the site's own)
    /// covers the client IP, regardless of whether IP restriction is enabled.
    /// </summary>
    bool IsCovered(string siteId, IPAddress clientIp);

    /// <summary>
    /// Returns the ids of the entries that are the last ones covering <paramref name="clientIp"/> somewhere
    /// IP restriction is enabled, so removing any of them would block the client. Each enabled context is
    /// checked: the global default (global entries) and each site with its own entries or mode
    /// (global entries plus that site's entries).
    /// </summary>
    IReadOnlyCollection<Guid> GetProtectedEntryIds(IPAddress clientIp);
}
