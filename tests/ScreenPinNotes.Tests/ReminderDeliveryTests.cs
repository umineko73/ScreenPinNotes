// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using ScreenPinNotes.Models;
using ScreenPinNotes.Services;

namespace ScreenPinNotes.Tests;

public class ReminderDeliveryTests
{
    [Fact]
    public void ReentrantDeliveryBlocksOnlyTheActiveNote()
    {
        var now = new DateTime(2026, 9, 10, 12, 0, 0);
        var first = new StickyNote { Reminder = new() { NextAt = now } };
        var second = new StickyNote { Reminder = new() { NextAt = now } };
        var delivery = new ReminderDelivery();
        var calls = 0;
        delivery.Deliver(first, now, now, reminder =>
        {
            calls++;
            reminder.NextAt = now; // モーダル表示中の再通知設定でも二重に開かない。
            Assert.False(delivery.IsDue(first, now));
            Assert.True(delivery.IsDue(second, now));
            delivery.Deliver(first, now, now, _ => calls++);
            delivery.Deliver(second, now, now, _ => calls++);
        });
        Assert.Equal(2, calls);
        Assert.True(delivery.IsDue(first, now));
        Assert.False(delivery.IsDue(second, now));
    }

    [Fact]
    public void DeliveryAdvancesScheduleBeforePresentationAndReleasesGuardOnFailure()
    {
        var now = new DateTime(2026, 9, 10, 12, 0, 0);
        var note = new StickyNote { Reminder = new() { NextAt = now, Recurrence = "Daily" } };
        var delivery = new ReminderDelivery();
        Assert.Throws<InvalidOperationException>(() => delivery.Deliver(note, now, now, reminder =>
        {
            Assert.Equal(now.AddDays(1), reminder.NextAt);
            Assert.Equal(now, reminder.LastTriggeredAt);
            Assert.Equal(now, note.UpdatedAt);
            throw new InvalidOperationException();
        }));
        Assert.True(delivery.IsDue(note, now.AddDays(1)));
    }

    private static StickyNote Due(string content) => new()
        { Content = content, Reminder = new ReminderSettings { NextAt = new DateTime(2026, 12, 29, 15, 0, 0) } };

    // 通知は Markdown を描けないので、印を外して読める文字にする。
    [Fact]
    public void NotificationWithBody_ShowsReadableText()
    {
        var note = Due("# 持ち物\r\n**駅前** [地図](https://example.com)\n\n- [ ] 保険証\n- [x] ==診察券==\n- 飲み物\n---\n![写真](assets/a.png)\n| 列1 | 列2 |\n|---|---|\n| a | b |\n```\ncode\n```");
        var (title, text) = ReminderDelivery.FormatNotificationWithBody(note, "**歯医者**の予約");
        Assert.Equal("歯医者の予約", title);
        Assert.Equal("15:00\n持ち物\n駅前 地図\n☐ 保険証\n☑ 診察券\n飲み物\n写真\n列1  列2\na  b\ncode", text);
    }

    [Fact]
    public void NotificationWithBody_HandlesUntitledEmptyLongAndLogNotes()
    {
        Assert.Equal(("買い物", "15:00\n牛乳"), ReminderDelivery.FormatNotificationWithBody(Due("- 買い物\n- 牛乳"), "- 買い物"));
        Assert.Equal(("題", "15:00"), ReminderDelivery.FormatNotificationWithBody(Due(""), "題"));
        var (title, text) = ReminderDelivery.FormatNotificationWithBody(Due(string.Concat(Enumerable.Repeat("😀", 5000))), string.Concat(Enumerable.Repeat("😀", 100)));
        Assert.True(title.Length <= 63 && text.Length <= 240);
        Assert.False(char.IsHighSurrogate(title[^2]) || char.IsHighSurrogate(text[^2]));
        var log = Due("1\n2\n3\n4\n5\n- 6 *x*\n");
        log.ExternalTailMode = true;
        Assert.Equal("15:00\n3\n4\n5\n- 6 *x*", ReminderDelivery.FormatNotificationWithBody(log, "app.log").Text);
    }

    [Theory]
    [InlineData("ja", "Windowsの通知に付箋の本文を出す")]
    [InlineData("en", "Show the note text in Windows notifications")]
    public void NotificationBody_IsOnByDefaultAndLocalized(string language, string label)
    {
        Assert.True(new AppSettings().ShowNoteTextInNotifications);
        Assert.Equal(label, LocalizationService.T("SettingsReminderNotificationBody", language));
        Assert.NotEqual("SettingsReminderHint", LocalizationService.T("SettingsReminderHint", language));
    }

    [Theory]
    [InlineData("ja", "非表示の付箋も通知する")]
    [InlineData("en", "Notify for hidden notes too")]
    public void NotifyHiddenNotes_IsOnByDefaultAndLocalized(string language, string label)
    {
        Assert.True(new AppSettings().NotifyHiddenNotes);
        Assert.Equal(label, LocalizationService.T("SettingsNotifyHiddenNotes", language));
    }

    [Fact]
    public void NotificationTruncationDoesNotSplitAnEmoji()
    {
        var title = new string('a', 229) + "🦊" + new string('b', 20);
        var text = ReminderDelivery.FormatNotification([(new DateTime(2026, 9, 10, 12, 0, 0), title)]);
        Assert.True(text.Length <= 240);
        Assert.EndsWith("…", text);
        Assert.False(char.IsHighSurrogate(text[^2]));
    }
}
