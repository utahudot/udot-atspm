#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Utah.Udot.Atspm.Infrastructure.Toolkit.Notifications;
using Xunit;

namespace Utah.Udot.Atspm.InfrastructureTests.ZZZ_ToolkitTests
{
    [Trait("Category", "Unit")]
    [Trait("Feature", "EventLogUtility")]
    public class NotificationTests
    {
        [Theory]
        [InlineData("eventlog.run.completed", "eventlog.run.completed", true)]
        [InlineData("eventlog.run.completed", "EVENTLOG.RUN.COMPLETED", true)]
        [InlineData("eventlog.run.completed", "eventlog.*.completed", true)]
        [InlineData("eventlog.device.connection_error", "eventlog.device.*", true)]
        [InlineData("eventlog.device.connection_error", "eventlog.*", false)]
        [InlineData("eventlog.device.connection_error", "eventlog.#", true)]
        [InlineData("eventlog.run.completed", "#", true)]
        [InlineData("watchdog.region2.detector", "eventlog.#", false)]
        [InlineData("", "eventlog.#", false)]
        [InlineData("eventlog.run.completed", "", false)]
        public void TopicMatcher_MatchesDotDelimitedWildcardPatterns(string topic, string pattern, bool expected)
        {
            Assert.Equal(expected, TopicMatcher.IsMatch(topic, pattern));
        }

        [Fact]
        public async Task NullNotificationPublisher_AcceptsNotificationAndCompletes()
        {
            var notification = new ServiceNotification(
                Topic: "eventlog.run.completed",
                SourceName: "DeviceEventLogWorkflow",
                Severity: NotificationSeverity.Warning,
                Title: "Event Log Run Completed with Errors",
                Summary: "482 succeeded, 5 connection errors, 3 file errors",
                Timestamp: DateTimeOffset.UtcNow,
                Details: new Dictionary<string, object>
                {
                    ["SucceededCount"] = 482,
                    ["ConnectionErrorCount"] = 5,
                    ["FileErrorCount"] = 3
                });

            await NullNotificationPublisher.Instance.PublishAsync(notification);

            Assert.Equal(482, notification.Details!["SucceededCount"]);
        }

        [Fact]
        public async Task NullNotificationPublisher_ThrowsOnNullNotification()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                NullNotificationPublisher.Instance.PublishAsync(null!));
        }
    }
}
