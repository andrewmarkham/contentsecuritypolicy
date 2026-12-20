using System;
using System.Collections.Generic;

namespace Jhoose.Security.Features.IpRestrictions.Models;

/// <summary>
/// The caller's IP address, the allow-list entries that cannot be removed without blocking them, and whether
/// the requested site's allow-list already covers the caller.
/// </summary>
public record IpRestrictionClientInfo(string? IpAddress, List<Guid> ProtectedEntryIds, bool IsCovered);
