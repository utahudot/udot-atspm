using System;
using System.Collections.Generic;
using System.Linq;
using Utah.Udot.Atspm.Business.Common;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.Data.Models.EventLogModels;
using Xunit;

namespace Utah.Udot.Atspm.ApplicationTests.Business.Common
{
    public class DetectionServiceTests
    {
        [Theory]
        [InlineData(DetectionTypes.SBP, "Stop Bar Presence")]
        [InlineData(DetectionTypes.PP, "Priority and Preemption")]
        public void LabelsKeepTheDetectionTypeAndAllLanesOnOneChannelRow(DetectionTypes type, string label)
        {
            var start = new DateTime(2026, 9, 8, 8, 0, 0);
            var on = start.AddSeconds(10);
            var off = start.AddSeconds(11);
            var approach = new Approach
            {
                Detectors =
                [
                    Detector(2, type, ["2"]),
                    Detector(12, type, ["Bus", "2", " 1 ", "bus"]),
                    Detector(10, type, ["10"]),
                    Detector(5, type, []),
                    Detector(13, DetectionTypes.AC, ["1"])
                ]
            };
            var events = new List<IndianaEvent>
            {
                new() { EventCode = 82, EventParam = 12, Timestamp = on },
                new() { EventCode = 82, EventParam = 13, Timestamp = on },
                new() { EventCode = 81, EventParam = 12, Timestamp = off }
            };

            var rows = new DetectionService().GetDetectionEvents(approach, start, start.AddMinutes(1), events, type);

            Assert.Equal(new[]
            {
                $"{label}, T lane 10, ch 10",
                $"{label}, T lane 2, ch 2",
                $"{label}, T lanes 1, 2, Bus, ch 12",
                $"{label}, T, ch 5"
            }, rows.Select(row => row.Name));
            var interval = Assert.Single(rows[2].Events);
            Assert.Equal(on, interval.DetectorOn);
            Assert.Equal(off, interval.DetectorOff);
        }

        [Theory]
        [InlineData(DetectionTypes.PP, "<Bus>", "&lt;Bus&gt;")]
        [InlineData(DetectionTypes.AC, "Stop A", "Stop A")]
        [InlineData(DetectionTypes.SBP, "Stop A", "Stop A")]
        public void PreservesIdentifierTextAndEncodesPriorityHtml(DetectionTypes type, string identifier, string expected)
        {
            var start = new DateTime(2026, 9, 8, 8, 0, 0);
            var approach = new Approach { Detectors = [Detector(1, type, [identifier])] };

            var row = Assert.Single(new DetectionService().GetDetectionEvents(approach, start, start.AddMinutes(1), [], type));

            Assert.Contains($", T lane {expected}, ch 1", row.Name);
        }

        private static Detector Detector(int channel, DetectionTypes type, List<string> identifiers) => new()
        {
            DetectorChannel = channel,
            MovementType = MovementTypes.T,
            DetectionTypes = [new DetectionType { Id = type }],
            LaneIdentifiers = identifiers
        };
    }
}
