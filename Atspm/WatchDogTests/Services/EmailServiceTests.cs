#region license
// Copyright 2026 Utah Departement of Transportation
// for WatchDogTests - %Namespace%/EmailServiceTests.cs
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Utah.Udot.Atspm.Business.Watchdog;
using Utah.Udot.Atspm.Data;
using Utah.Udot.Atspm.Data.Enums;
using Utah.Udot.Atspm.Data.Models;
using Utah.Udot.Atspm.WatchDog.Services;
using Xunit;

namespace Utah.Udot.Atspm.WatchDogTests.Services
{
    public class EmailServiceTests
    {
        [Fact()]
        public async void CreateAndSendEmailTest()
        {
            var loggerMock = new Mock<ILogger<WatchdogEmailService>>();
            var smtpLoggerMock = new Mock<ILogger<SmtpEmailService>>();
            var configurationMock = new Mock<IOptionsSnapshot<EmailConfiguration>>();
            var mailMock = new SmtpEmailService(configurationMock.Object, smtpLoggerMock.Object);
            var emailService = new WatchdogEmailService(loggerMock.Object, mailMock);
            var emailOptions = new EmailOptions
            {
                PreviousDayPMPeakEnd = 17,
                PreviousDayPMPeakStart = 18,
                ScanDate = new DateTime(2023, 8, 24),
                ScanDayEndHour = 5,
                ScanDayStartHour = 1,
                WeekdayOnly = false,
                DefaultEmailAddress = "derekjlowe@gmail.com",
                EmailAllErrors = true
            };

            var region1MockLocation = new Mock<Location>();
            region1MockLocation.Object.Id = 1; // Updated Id
            region1MockLocation.Object.LocationIdentifier = "1001"; // Updated LocationId
            region1MockLocation.Object.Latitude = 40.326352;
            region1MockLocation.Object.Longitude = -111.724889;
            region1MockLocation.Object.PrimaryName = "1600 N (SR-241)";
            region1MockLocation.Object.SecondaryName = "1200 W";
            //region1MockLocation.Object.Ipaddress = IPAddress.Parse("10.163.6.51");
            region1MockLocation.Object.RegionId = 1;
            region1MockLocation.Object.Areas = new List<Area>() { new Area { Id = 1, Name = "Area 1" }, new Area { Id = 2, Name = "Area 2" } };
            region1MockLocation.Object.JurisdictionId = 1;
            region1MockLocation.Object.Jurisdiction = new Jurisdiction { Id = 1, Name = "Jurisdiction 1" };
            //region1MockLocation.Object.ControllerTypeId = 2; // Updated ControllerTypeId
            region1MockLocation.Object.ChartEnabled = true;
            region1MockLocation.Object.VersionAction = LocationVersionActions.Initial;
            region1MockLocation.Object.Note = "Initial - WAS #6500";
            region1MockLocation.Object.Start = new DateTime(1900, 1, 1);
            region1MockLocation.Object.PedsAre1to1 = true;

            region1MockLocation.Setup(s => s.Jurisdiction).Returns(new Jurisdiction { Id = 1, Name = "Jurisdiction 1" });

            var directionType = new Mock<DirectionType>();
            directionType.Object.Description = "Westbound";
            directionType.Object.Abbreviation = "WB";
            directionType.Object.Id = (DirectionTypes)4;
            directionType.Object.DisplayOrder = 2;

            var approach = new Mock<Approach>();
            approach.Object.Id = 11; // Updated Id
            approach.Object.LocationId = 2840; // Updated LocationId
            approach.Object.DirectionTypeId = DirectionTypes.WB;
            approach.Object.Description = "WBT Ph2";
            approach.Object.Mph = 35;
            approach.Object.ProtectedPhaseNumber = 2;
            approach.Object.IsProtectedPhaseOverlap = false;
            approach.Object.PermissivePhaseNumber = null;
            approach.Object.IsPermissivePhaseOverlap = false;
            approach.Object.PedestrianPhaseNumber = null;
            approach.Object.IsPedestrianPhaseOverlap = false;
            approach.Object.PedestrianDetectors = null;
            approach.Object.DirectionType = directionType.Object;

            var mockDetector1 = new Mock<Detector>();
            mockDetector1.Object.ApproachId = 11;
            mockDetector1.Object.DateAdded = new DateTime(2019, 12, 16);
            mockDetector1.Object.DateDisabled = null;
            mockDetector1.Object.DecisionPoint = null;
            mockDetector1.Object.DetectorChannel = 22;
            mockDetector1.Object.MovementType = MovementTypes.T;
            mockDetector1.Object.LaneType = LaneTypes.V;
            //mockDetector1.Object.DetectionHardwareId = DetectionHardwareTypes.WavetronixMatrix;
            mockDetector1.Object.DectectorIdentifier = "638722";
            mockDetector1.Object.DistanceFromStopBar = null;
            mockDetector1.Object.Id = 11;
            mockDetector1.Object.LaneIdentifiers = ["1"];
            //mockDetector1.Object.LaneTypeId = LaneTypes.V;
            mockDetector1.Object.LatencyCorrection = 0;
            mockDetector1.Object.MinSpeedFilter = null;
            mockDetector1.Object.MovementDelay = null;
            //mockDetector1.Object.MovementTypeId = MovementTypes.T;

            approach.Setup(a => a.Location).Returns(region1MockLocation.Object);
            mockDetector1.Setup(a => a.Approach).Returns(approach.Object);
            region1MockLocation.Setup(a => a.Approaches).Returns(new List<Approach> { approach.Object });


            var errors = new List<WatchDogLogEvent>
            {
                new WatchDogLogEvent(1, "1001", DateTime.Now, WatchDogComponentType.Location, 1, WatchDogIssueType.RecordCount, "Details 1", null),
                new WatchDogLogEvent(1, "1001", DateTime.Now, WatchDogComponentType.Detector, 11, WatchDogIssueType.LowDetectorHits, "Details 2", null),
                new WatchDogLogEvent(1, "1001", DateTime.Now, WatchDogComponentType.Approach, 11, WatchDogIssueType.StuckPed, "Details 3", 2),
                new WatchDogLogEvent(1, "1001", DateTime.Now, WatchDogComponentType.Approach, 11, WatchDogIssueType.ForceOffThreshold, "Details 4", 2),
                new WatchDogLogEvent(1, "1001", DateTime.Now, WatchDogComponentType.Approach, 11, WatchDogIssueType.MaxOutThreshold, "Details 5", 2)
            };

            var regions = new List<Region> { new Region { Id = 1, Description = "Region 1" }, new Region { Id = 2, Description = "Region 2" } };
            var userRegions = new List<UserRegion> { new UserRegion { RegionId = 1, UserId = "1" }, new UserRegion { RegionId = 2, UserId = "2" } };

            var areas = new List<Area> { new Area { Id = 1, Name = "Area 1" }, new Area { Id = 2, Name = "Area 2" } };
            var userAreas = new List<UserArea> { new UserArea { AreaId = 1, UserId = "1" }, new UserArea { AreaId = 2, UserId = "2" } };

            var jurisdictions = new List<Jurisdiction> { new Jurisdiction { Id = 1, Name = "Jurisdiction 1" }, new Jurisdiction { Id = 2, Name = "Jurisdiction 2" } };
            var userJurisdictions = new List<UserJurisdiction> { new UserJurisdiction { JurisdictionId = 1, UserId = "1" }, new UserJurisdiction { JurisdictionId = 2, UserId = "2" } };

            var mockUser1 = new Mock<ApplicationUser>();
            mockUser1.Object.Id = "1";
            mockUser1.Object.Email = "user1@example.com";
            mockUser1.Object.FirstName = "Derek";
            mockUser1.Object.LastName = "Lowe";
            mockUser1.Object.PhoneNumber = "555-555-5555";
            mockUser1.Object.PhoneNumberConfirmed = true;
            mockUser1.Object.UserName = "dlowe";
            mockUser1.Object.EmailConfirmed = true;
            mockUser1.Object.LockoutEnabled = false;
            mockUser1.Object.AccessFailedCount = 0;
            mockUser1.Object.TwoFactorEnabled = false;
            mockUser1.Object.SecurityStamp = "123456";
            mockUser1.Object.PasswordHash = "123456";
            mockUser1.Setup(u => u.Id).Returns("1");
            mockUser1.Setup(u => u.Email).Returns("user1@example.com");

            var mockUser2 = new Mock<ApplicationUser>();
            mockUser2.Object.Id = "2";
            mockUser2.Object.Email = "user2@example.com";
            mockUser2.Object.FirstName = "Derek";
            mockUser2.Object.LastName = "Lowe";
            mockUser2.Object.PhoneNumber = "555-555-5555";
            mockUser2.Object.PhoneNumberConfirmed = true;
            mockUser2.Object.UserName = "dlowe";
            mockUser2.Object.EmailConfirmed = true;
            mockUser2.Object.LockoutEnabled = false;
            mockUser2.Object.AccessFailedCount = 0;
            mockUser2.Object.TwoFactorEnabled = false;
            mockUser2.Object.SecurityStamp = "123456";
            mockUser2.Object.PasswordHash = "123456";
            mockUser2.Setup(u => u.Id).Returns("2");
            mockUser2.Setup(u => u.Email).Returns("user2@example.com");


            var recipients = new List<WatchdogEmailRecipient>
            {
                new WatchdogEmailRecipient
                {
                    UserId = "1",
                    Email = "user1@example.com",
                    DisplayName = "Derek Lowe",
                    IsAdmin = true,
                    IsWatchdogSubscriber = true,
                    RegionIds = new List<int> { 1 },
                    JurisdictionIds = new List<int> { 1 },
                    AreaIds = new List<int> { 1 }
                },
                new WatchdogEmailRecipient
                {
                    UserId = "2",
                    Email = "user2@example.com",
                    DisplayName = "Derek Lowe",
                    IsAdmin = false,
                    IsWatchdogSubscriber = true,
                    RegionIds = new List<int> { 2 },
                    JurisdictionIds = new List<int> { 2 },
                    AreaIds = new List<int> { 2 }
                }
            };

            var Locations = new List<Location> { region1MockLocation.Object };

            //SmtpClient smtp = new SmtpClient(emailOptions.EmailServer);
            //if (emailOptions.Port.HasValue)
            //    smtp.Port = emailOptions.Port.Value;
            //if (emailOptions.Password != null)
            //    smtp.Credentials = new NetworkCredential(emailOptions.UserName, emailOptions.Password);
            //if (emailOptions.EnableSsl.HasValue)
            //    smtp.EnableSsl = emailOptions.EnableSsl.Value;


            var recordsFromTheDayBefore = new List<WatchDogLogEvent>();


            await emailService.SendAllEmails(emailOptions, errors, errors, errors, Locations, recipients, jurisdictions, areas, regions, recordsFromTheDayBefore);

            Assert.Equal(2, recipients.Count);
            Assert.Contains(recipients, r => r.CanReceiveAllLocationsEmail);
            Assert.Contains(recipients, r => r.RegionIds.Contains(1));
        }
    }
}
