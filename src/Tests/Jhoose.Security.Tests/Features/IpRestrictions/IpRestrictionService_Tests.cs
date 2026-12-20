using System;
using System.Collections.Generic;
using System.Net;

using Jhoose.Security.Features.Core;
using Jhoose.Security.Features.IpRestrictions.Models;
using Jhoose.Security.Features.IpRestrictions.Services;
using Jhoose.Security.Features.Settings.Models;
using Jhoose.Security.Features.Settings.Repository;

using NSubstitute;

using NUnit.Framework;

namespace Jhoose.Security.Tests.Features.IpRestrictions
{
    [TestFixture]
    public class IpRestrictionService_Tests
    {
        private ISecurityRepository<IpRestrictionEntry> entryRepository;
        private ISettingsRepository settingsRepository;
        private IpRestrictionService service;

        [SetUp]
        public void SetUp()
        {
            entryRepository = Substitute.For<ISecurityRepository<IpRestrictionEntry>>();
            settingsRepository = Substitute.For<ISettingsRepository>();
            service = new IpRestrictionService(entryRepository, settingsRepository);
        }

        private void SetMode(string mode, Dictionary<string, string> siteModes = null)
        {
            var settings = new CspSettings { IpRestrictionMode = mode };
            if (siteModes != null)
            {
                settings.IpRestrictionModesBySite = siteModes;
            }
            settingsRepository.Load().Returns(settings);
        }

        [Test]
        public void Disabled_AllowsAnyAddress()
        {
            SetMode("off");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>());

            var result = service.IsAllowed("site1", IPAddress.Parse("198.51.100.1"));

            Assert.That(result, Is.True);
        }

        [Test]
        public void Enabled_NoEntries_BlocksEverything()
        {
            SetMode("on");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>());

            var result = service.IsAllowed("site1", IPAddress.Parse("198.51.100.1"));

            Assert.That(result, Is.False);
        }

        [Test]
        public void Enabled_GlobalEntryMatches_Allowed()
        {
            SetMode("on");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>
            {
                new(Guid.NewGuid(), "198.51.100.1", "*"),
            });

            var result = service.IsAllowed("site1", IPAddress.Parse("198.51.100.1"));

            Assert.That(result, Is.True);
        }

        [Test]
        public void Enabled_GlobalEntryDoesNotMatch_Blocked()
        {
            SetMode("on");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>
            {
                new(Guid.NewGuid(), "198.51.100.1", "*"),
            });

            var result = service.IsAllowed("site1", IPAddress.Parse("198.51.100.2"));

            Assert.That(result, Is.False);
        }

        [Test]
        public void Enabled_SiteSpecificEntry_AllowedOnlyForThatSite()
        {
            SetMode("on");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>
            {
                new(Guid.NewGuid(), "203.0.113.0/24", "site1"),
            });

            Assert.That(service.IsAllowed("site1", IPAddress.Parse("203.0.113.42")), Is.True);
            Assert.That(service.IsAllowed("site2", IPAddress.Parse("203.0.113.42")), Is.False);
        }

        [Test]
        public void Enabled_UnionOfGlobalAndSiteEntries_BothApply()
        {
            SetMode("on");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>
            {
                new(Guid.NewGuid(), "198.51.100.1", "*"),
                new(Guid.NewGuid(), "203.0.113.5", "site1"),
            });

            Assert.That(service.IsAllowed("site1", IPAddress.Parse("198.51.100.1")), Is.True);
            Assert.That(service.IsAllowed("site1", IPAddress.Parse("203.0.113.5")), Is.True);
            Assert.That(service.IsAllowed("site2", IPAddress.Parse("198.51.100.1")), Is.True);
            Assert.That(service.IsAllowed("site2", IPAddress.Parse("203.0.113.5")), Is.False);
        }

        [Test]
        public void Enabled_Ipv6ClientAgainstIpv6CidrEntry_Allowed()
        {
            SetMode("on");
            entryRepository.Load().Returns(new List<IpRestrictionEntry>
            {
                new(Guid.NewGuid(), "2001:db8::/32", "*"),
            });

            var result = service.IsAllowed("site1", IPAddress.Parse("2001:db8:abcd::1"));

            Assert.That(result, Is.True);
        }

        [Test]
        public void SiteModeOverridesGlobalMode()
        {
            SetMode("on", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["site1"] = "off",
            });
            entryRepository.Load().Returns(new List<IpRestrictionEntry>());

            Assert.That(service.IsAllowed("site1", IPAddress.Parse("198.51.100.1")), Is.True);
            Assert.That(service.IsAllowed("site2", IPAddress.Parse("198.51.100.1")), Is.False);
        }
    
        private static readonly IPAddress Client = IPAddress.Parse("203.0.113.7");

        private IpRestrictionEntry[] SetEntries(params IpRestrictionEntry[] entries)
        {
            entryRepository.Load().Returns(new List<IpRestrictionEntry>(entries));
            return entries;
        }

        private static IpRestrictionEntry Entry(string value, string site = "*") => new(Guid.NewGuid(), value, site);

        [Test]
        public void GetProtectedEntryIds_OnlyEntryCoveringClient_IsProtected()
        {
            SetMode("on");
            var entries = SetEntries(Entry("203.0.113.0/24"), Entry("198.51.100.1"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.EquivalentTo(new[] { entries[0].Id }));
        }

        [Test]
        public void GetProtectedEntryIds_TwoEntriesCoverClient_NeitherIsProtected()
        {
            SetMode("on");
            SetEntries(Entry("203.0.113.0/24"), Entry("203.0.113.7"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.Empty);
        }

        [Test]
        public void GetProtectedEntryIds_ModeOff_NothingIsProtected()
        {
            SetMode("off");
            SetEntries(Entry("203.0.113.7"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.Empty);
        }

        [Test]
        public void GetProtectedEntryIds_SiteEntry_UsesSiteMode()
        {
            SetMode("off", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["site1"] = "on" });
            var entries = SetEntries(Entry("203.0.113.7", "site1"), Entry("203.0.113.7", "site2"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.EquivalentTo(new[] { entries[0].Id }));
        }

        [Test]
        public void GetProtectedEntryIds_GlobalEntryBackedUpBySiteEntry_ProtectedOnlyForGlobalContext()
        {
            // The site entry also covers the client on site1, but the global default still relies on the global entry.
            SetMode("on");
            var entries = SetEntries(Entry("203.0.113.7"), Entry("203.0.113.0/24", "site1"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.EquivalentTo(new[] { entries[0].Id }));
        }

        [Test]
        public void GetProtectedEntryIds_GlobalOffButSiteOn_GlobalEntryIsProtected()
        {
            SetMode("off", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["site1"] = "on" });
            var entries = SetEntries(Entry("203.0.113.7"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.EquivalentTo(new[] { entries[0].Id }));
        }

        [Test]
        public void GetProtectedEntryIds_GlobalOff_SiteEntryBacksUpGlobalEntryOnSite_NothingIsProtected()
        {
            SetMode("off", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["site1"] = "on" });
            SetEntries(Entry("203.0.113.7"), Entry("203.0.113.7", "site1"));

            Assert.That(service.GetProtectedEntryIds(Client), Is.Empty);
        }
    
        [Test]
        public void IsCovered_ModeOff_StillReportsCoverage()
        {
            SetMode("off");
            SetEntries(Entry("203.0.113.0/24"));

            Assert.That(service.IsCovered("*", Client), Is.True);
            Assert.That(service.IsCovered("site1", Client), Is.True);
        }

        [Test]
        public void IsCovered_SiteEntry_OnlyCoversThatSite()
        {
            SetMode("on");
            SetEntries(Entry("203.0.113.7", "site1"));

            Assert.That(service.IsCovered("site1", Client), Is.True);
            Assert.That(service.IsCovered("site2", Client), Is.False);
            Assert.That(service.IsCovered("*", Client), Is.False);
        }

        [Test]
        public void IsCovered_NoMatchingEntry_ReturnsFalse()
        {
            SetMode("on");
            SetEntries(Entry("198.51.100.0/24"));

            Assert.That(service.IsCovered("*", Client), Is.False);
        }
    }
}
