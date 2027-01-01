# Time off calendar

The Time off calendar shows who is off on each day. Every Person can open it.
Every Person sees everyone's Time off here and manages their own Time off below the calendar.
A Planner changes the Time off of other People in the Schedule. See [Schedule view](schedule.md).

![The Time off calendar for January 2027 with Time off of two People and two days off](images/time-off.png)

## Read it

- The page shows one month as a wall calendar. It opens on the current month.
- Weeks run from Monday to Sunday. The grid shows full weeks.
  Days of the previous and next month are grey. Their Time off still shows.
- Each Time off is a bar with the name of the Person. The bar covers all days of the Time off, also weekends, public holidays and Company days off.
  The day number and the name of a day off stay above the bars.
- Time off that crosses a Sunday continues in the next week. The name repeats there. The bar has a flat edge where it continues.
- A bar that starts in the middle of a day means the Time off starts in the afternoon.
  A bar that ends in the middle of a day means the Time off ends in the morning. A one-day half day fills half of the day.
- Bars that overlap sit under each other, sorted by name. A week row grows taller when many People are off.
- Point at a bar to see the full name when it is cut off.

## Move around

Select the arrows to go to the previous or next month. Select **Today** to return to the current month.

## Manage your own Time off

Below the calendar, the section **Your Time off in <year>** lists your Time off for that year.
Each item shows the dates, the working days and a status. Select the arrows next to the year to look back or ahead.
You need no approval, and you can also change Time off in the past.

1. Select **Add Time off** to add Time off. Select **Change** on an item to change it.
2. Choose the days. For one day, choose **Whole day**, **Morning** or **Afternoon**.
3. For more days, choose if the first day is **Afternoon only** and if the last day is **Morning only**.
4. Select **Save**. Select **Delete** in the form of an existing Time off to remove it. Select **Cancel** to close the form without a save.

## Read the year heatmap

To the right of the list, the heatmap shows your whole year. On a screen narrower than 1300 pixels, it sits under the list.
It has one row for each month and one square for each day. The year arrows move the list and the heatmap together.

- A whole day off is filled with the primary colour. A morning off fills the left half of the square. An afternoon off fills the right half.
- Public holidays, Company days off and weekends have their own shades. Today has an outline.
- The legend under the heatmap explains the colours.
- Point at a day, or use a screen reader, to read its date, the name of the day off and the Time off.
- Select a coloured day, or move to it with the Tab key and press Enter, to open the form of that Time off.
  The days of that Time off get an outline while the form is open. Empty days do nothing.

The server applies its rules. Time off that overlaps other Time off merges into one item.
Headroom refuses Time off after your end date and shows the reason. The list and the calendar update after each save.
