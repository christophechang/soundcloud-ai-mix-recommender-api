using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Changsta.Ai.Core.BusinessProcesses.Radio;
using Changsta.Ai.Core.Contracts.Radio;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Core.Dtos;
using Changsta.Ai.Core.Exceptions;
using Changsta.Ai.Interface.Api.Controllers;
using Changsta.Ai.Interface.Api.ViewModels;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Radio
{
    [TestFixture]
    public sealed class RadioControllerTests
    {
        [Test]
        public async Task GetStationsAsync_returns_200()
        {
            IActionResult result = await MakeController().GetStationsAsync(CancellationToken.None);
            result.Should().BeOfType<OkObjectResult>();
        }

        [Test]
        public async Task GetStationsAsync_response_has_three_stations()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;
            response.Stations.Should().HaveCount(3);
        }

        [Test]
        public async Task GetStationsAsync_default_station_id_is_touchdown_fm()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;
            response.DefaultStationId.Should().Be("140");
        }

        [Test]
        public async Task GetStationsAsync_each_station_has_current_slot()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;
            foreach (RadioStationVm station in response.Stations)
            {
                station.CurrentSlot.Should().NotBeNull();
            }
        }

        [Test]
        public async Task GetStationsAsync_current_slot_mix_includes_intro()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;
            foreach (RadioStationVm station in response.Stations)
            {
                station.CurrentSlot.Mix.Intro.Should().Be($"Intro copy for mix-{station.Id}.");
            }
        }

        [Test]
        public async Task GetStationsAsync_current_slot_mix_includes_tracklist_in_order()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;
            foreach (RadioStationVm station in response.Stations)
            {
                station.CurrentSlot.Mix.Tracklist.Should().SatisfyRespectively(
                    first =>
                    {
                        first.Artist.Should().Be($"Artist 1 for mix-{station.Id}");
                        first.Title.Should().Be($"Track 1 for mix-{station.Id}");
                        first.CuePointSeconds.Should().Be(0);
                    },
                    second =>
                    {
                        second.Artist.Should().Be($"Artist 2 for mix-{station.Id}");
                        second.Title.Should().Be($"Track 2 for mix-{station.Id}");
                        second.CuePointSeconds.Should().Be(74);
                    });
            }
        }

        [Test]
        public async Task GetStationsAsync_each_station_has_frequency()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;
            foreach (RadioStationVm station in response.Stations)
            {
                station.Frequency.Should().NotBeNullOrEmpty();
            }
        }

        [Test]
        public async Task GetStationsAsync_surfaces_relaxed_rules_on_a_compromised_slot()
        {
            string[] relaxed =
            {
                "Artist repetition penalty relaxed.",
                "Score threshold relaxed — picking from any unused mix.",
            };

            var ok = (OkObjectResult)await MakeController(relaxed).GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;

            foreach (RadioStationVm station in response.Stations)
            {
                station.CurrentSlot.RelaxedRules.Should().Equal(relaxed);
            }
        }

        [Test]
        public async Task GetStationsAsync_relaxed_rules_is_empty_for_a_clean_slot()
        {
            var ok = (OkObjectResult)await MakeController().GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;

            foreach (RadioStationVm station in response.Stations)
            {
                station.CurrentSlot.RelaxedRules.Should().BeEmpty();
            }
        }

        [Test]
        public async Task GetStationsAsync_keeps_relaxed_rules_separate_from_audit_warnings()
        {
            string[] relaxed = { "Genre clustering penalty relaxed." };

            var ok = (OkObjectResult)await MakeController(relaxed).GetStationsAsync(CancellationToken.None);
            var response = (RadioResponse)ok.Value!;

            foreach (RadioStationVm station in response.Stations)
            {
                station.CurrentSlot.Warnings.Should().BeEmpty();
                station.CurrentSlot.RelaxedRules.Should().Equal(relaxed);
            }
        }

        [Test]
        public void GetStationsAsync_supports_legacy_now_spinning_program_route()
        {
            var attributes = typeof(RadioController)
                .GetMethod(nameof(RadioController.GetStationsAsync))!
                .GetCustomAttributes(typeof(HttpGetAttribute), inherit: false)
                .Cast<HttpGetAttribute>()
                .Select(a => a.Template)
                .ToArray();

            attributes.Should().Contain("/api/catalog/now-spinning/program");
        }

        [Test]
        public async Task GetStationsAsync_returns_503_when_station_unavailable()
        {
            var controller = new RadioController(new ThrowingUseCase());
            IActionResult result = await controller.GetStationsAsync(CancellationToken.None);
            var status = result.Should().BeOfType<ObjectResult>().Subject;
            status.StatusCode.Should().Be(503);
        }

        private static RadioController MakeController(string[]? relaxedRules = null) =>
            new RadioController(new StubUseCase(MakeResult(relaxedRules)));

        private static RadioScheduleResultDto MakeResult(string[]? relaxedRules = null)
        {
            var now = DateTimeOffset.UtcNow;
            var stations = RadioTestConfig.Definitions.Stations
                .Select(s => new RadioStationScheduleDto
                {
                    Id = s.Id,
                    Slug = s.Slug,
                    Strapline = s.Strapline,
                    Name = s.Name,
                    Frequency = s.Frequency,
                    Description = s.Description,
                    IsDefault = s.IsDefault,
                    CurrentSlot = new RadioHourSlotDto
                    {
                        Hour = now.Hour,
                        Mix = M($"mix-{s.Id}", s.Genres[0]),
                        IsCurrent = true,
                        RelaxedRules = relaxedRules ?? Array.Empty<string>(),
                    },
                })
                .ToArray();

            return new RadioScheduleResultDto
            {
                GeneratedAtUtc = now,
                ScheduleDate = DateOnly.FromDateTime(now.UtcDateTime).ToString("yyyy-MM-dd"),
                Timezone = "UTC",
                CurrentHour = now.Hour,
                DefaultStationId = RadioTestConfig.Definitions.DefaultStationId,
                Stations = stations,
            };
        }

        private static Mix M(string id, string genre) => new Mix
        {
            Id = id,
            Title = $"A - {id}",
            Url = $"https://sc.test/{id}",
            Intro = $"Intro copy for {id}.",
            Genre = genre,
            Energy = "mid",
            BpmMin = 125,
            Tracklist = new[]
            {
                new Track { Artist = $"Artist 1 for {id}", Title = $"Track 1 for {id}", CuePointSeconds = 0 },
                new Track { Artist = $"Artist 2 for {id}", Title = $"Track 2 for {id}", CuePointSeconds = 74 },
            },
        };

        private sealed class StubUseCase : IGetRadioScheduleUseCase
        {
            private readonly RadioScheduleResultDto _r;

            internal StubUseCase(RadioScheduleResultDto r) => _r = r;

            public Task<RadioScheduleResultDto> GetAsync(CancellationToken cancellationToken) => Task.FromResult(_r);
        }

        private sealed class ThrowingUseCase : IGetRadioScheduleUseCase
        {
            public Task<RadioScheduleResultDto> GetAsync(CancellationToken cancellationToken)
                => throw new RadioStationUnavailableException("140", "No mixes found.");
        }
    }
}
