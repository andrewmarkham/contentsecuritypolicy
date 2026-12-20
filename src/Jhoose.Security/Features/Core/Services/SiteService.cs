using System.Collections.Generic;
using System.Linq;

using EPiServer.Core;

using Jhoose.Security.Features.Core.Model;

using Microsoft.AspNetCore.Http;

#if CMS13
using EPiServer.Applications;
#else
using EPiServer.Web;
#endif

namespace Jhoose.Security.Features.Core.Services;

#if CMS13
/// <summary>
/// CMS13 replaces site definitions with applications. Applications are identified by their
/// <see cref="Application.Name"/> (the site definition shim returns an empty Guid for every site),
/// and <see cref="Application.DisplayName"/> is the human readable name.
/// </summary>
public class SiteService(IApplicationResolver applicationResolver, IApplicationRepository applicationRepository) : ISiteService
{
    public IEnumerable<Site> GetSites()
    {
        var sites = applicationRepository.List()
            .OfType<IRoutableApplication>() // Only applications that are served by hosts
            .OfType<Application>()
            .Select(app => new Site
            {
                Id = app.Name,
                Name = string.IsNullOrWhiteSpace(app.DisplayName) ? app.Name : app.DisplayName
            })
            .OrderBy(site => site.Name)
            .ToList();

        return sites;
    }

    public string? ResolveSiteId(HttpResponse response)
    {
        var host = response?.HttpContext?.Request?.Host.Host;

        return ResolveSiteId(host!);
    }

    public string? ResolveSiteId(string hostName)
    {
        var resolution = applicationResolver.GetByHostname(hostName, true);
        return resolution?.Application?.Name;
    }

    public string? ResolveSiteId(ContentReference contentReference)
    {
        var application = applicationResolver.GetByContent(contentReference, true);
        return application?.Name;
    }
}
#else
public class SiteService(ISiteDefinitionResolver siteDefinitionResolver, ISiteDefinitionRepository siteDefinitionRepository) : ISiteService
{
    public IEnumerable<Site> GetSites()
    {
        var sites = siteDefinitionRepository.List()
            .Where(site => site.SiteUrl is not null) // Filter out sites without a URL
            .Select(site => new Site { Id = site.Id.ToString(), Name = site.Name })
            .OrderBy(site => site.Name)
            .ToList();

        return sites;
    }

    public string? ResolveSiteId(HttpResponse response)
    {
        var host = response?.HttpContext?.Request?.Host.Host;

        return ResolveSiteId(host!);
    }

    public string? ResolveSiteId(string hostName)
    {
        var siteDefinition = siteDefinitionResolver.GetByHostname(hostName, true, out var hostDefinition);
        return siteDefinition?.Id.ToString();
    }

    public string? ResolveSiteId(ContentReference contentReference)
    {
        var siteDefinition = siteDefinitionResolver.GetByContent(contentReference, true);
        return siteDefinition?.Id.ToString();
    }
}
#endif
