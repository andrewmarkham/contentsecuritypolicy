using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

using Jhoose.Security.Features.Core;
using Jhoose.Security.Features.IpRestrictions.Models;
using Jhoose.Security.Features.Settings.Repository;

namespace Jhoose.Security.Features.IpRestrictions.Services;

public class IpRestrictionService(
    ISecurityRepository<IpRestrictionEntry> ipRestrictionRepository,
    ISettingsRepository settingsRepository) : IIpRestrictionService
{
    public bool IsAllowed(string siteId, IPAddress clientIp)
    {
        var settings = settingsRepository.Load();
        if (!settings.IsIpRestrictionEnabledForSite(siteId))
        {
            return true;
        }

        return IsCovered(siteId, clientIp);
    }

    public bool IsCovered(string siteId, IPAddress clientIp)
    {
        var normalizedSiteId = NormalizeSite(siteId);

        return (ipRestrictionRepository.Load() ?? [])
            .Where(entry => AppliesTo(entry, normalizedSiteId))
            .Any(entry => IpNetworkParser.TryParse(entry.Value, out var network) && network.Contains(clientIp));
    }

    public IReadOnlyCollection<Guid> GetProtectedEntryIds(IPAddress clientIp)
    {
        var settings = settingsRepository.Load();
        var entries = (ipRestrictionRepository.Load() ?? []).ToList();

        var coveringEntries = entries
            .Where(entry => IpNetworkParser.TryParse(entry.Value, out var network) && network.Contains(clientIp))
            .ToList();

        // Every context in which IP restriction can be enforced: the global default, plus each site that
        // has its own mode or its own entries (sites with neither behave exactly like the global default).
        var contexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { GlobalSite };
        contexts.UnionWith((settings.IpRestrictionModesBySite ?? []).Keys.Select(NormalizeSite));
        contexts.UnionWith(entries.Select(entry => NormalizeSite(entry.Site)));

        var protectedIds = new HashSet<Guid>();

        foreach (var context in contexts.Where(settings.IsIpRestrictionEnabledForSite))
        {
            var coveringInContext = coveringEntries
                .Where(entry => AppliesTo(entry, context))
                .Take(2)
                .ToList();

            // Exactly one entry lets the client in here, so removing it would block them.
            if (coveringInContext.Count == 1)
            {
                protectedIds.Add(coveringInContext[0].Id);
            }
        }

        return protectedIds;
    }

    private const string GlobalSite = "*";

    private static string NormalizeSite(string? site) => string.IsNullOrWhiteSpace(site) ? GlobalSite : site.Trim();

    private static bool AppliesTo(IpRestrictionEntry entry, string context)
    {
        var site = NormalizeSite(entry.Site);
        return site == GlobalSite || site.Equals(context, StringComparison.OrdinalIgnoreCase);
    }
}
