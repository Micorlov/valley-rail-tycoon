using System;
using ValleyRail.Core;
partial class Program
{
    // Daily-bonus reminder: fires at 18:00 local, today only while today's bonus is unpaid and an hour or more away.
    static void CheckReminder()
    {
        var day=new DateTime(2026,12,5);
        Assert(Reminder.When(day.AddHours(9),false)==day.AddHours(18),"Unpaid in the morning: this evening, so the streak can be kept");
        Assert(Reminder.When(day.AddHours(17),false)==day.AddHours(18),"Unpaid an hour before: still this evening");
        Assert(Reminder.When(day.AddHours(17.5),false)==day.AddDays(1).AddHours(18),"Unpaid with under an hour to go: tomorrow, not a ping right away");
        Assert(Reminder.When(day.AddHours(20),false)==day.AddDays(1).AddHours(18),"Unpaid after the evening: tomorrow");
        Assert(Reminder.When(day.AddHours(9),true)==day.AddDays(1).AddHours(18),"Paid today: tomorrow evening");
        Assert(Reminder.When(day.AddHours(23.99),true)==day.AddDays(1).AddHours(18),"Paid late at night: the next evening, not two days on");
        Assert(Reminder.When(new DateTime(2026,12,31,22,0,0),true)==new DateTime(2027,1,1,18,0,0),"Crosses the year");
        Assert(Reminder.Text(3,15000)==$"Your day 3 bonus of ${15000:N0} is waiting. Keep your streak going!","Streak day named with its amount");
        Assert(Reminder.Text(1,5000)==$"Your daily bonus of ${5000:N0} is waiting.","Day 1 does not claim a streak");
    }
}
