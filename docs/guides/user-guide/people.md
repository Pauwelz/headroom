# People page (Planners only)

The server refuses this page for a Person who is not a Planner.

The page has up to four boxes. A box shows only when it has People.

- **Add a Person** is always at the top. It also has the link to the import from Entra ID.
- **New and starting soon** lists the People whose first Contract started 30 days ago or later, also when it starts in the future.
  The first to start comes first.
- **Leaving soon** lists the People with an end date of today or later. The first to leave comes first.
- **Everyone** lists all People who have not left, with their photo or initials, hours and notes.
  Search finds a name or email. **Show the N who left** adds the People who left.

![The People page with the Add a Person and Everyone boxes](images/people.png)

Each row of **New and starting soon** and **Leaving soon** has:

- The photo from Entra ID, or the initials.
- The first or the last working day.
- The hours each week, for example "40 h, Mon–Fri". Select them to edit the Contract that applies now.
- The **Planner** switch.
- The **⋮** menu: **Edit name**, **Add Contract** (new hours from a date) and **Open details**.

Select a name in **Everyone**, or **Open details** in the menu, to open the details panel.
The panel has the Details, Contracts and Employment cards below. Close it with **✕** or Escape.

Status values:

| Status | Meaning |
| --- | --- |
| Active | Has a Contract now, and no end date in the past |
| Starts later | The first Contract starts after today |
| Leaving | The end date is today or later |
| Left | The end date is before today |

## Import from Entra ID

The import adds the members of the Entra ID group that a Planner chose in [Settings](settings.md).

1. Select **Import from Entra ID** in the **Add a Person** box. Headroom may send you to Microsoft for a moment, then shows the import page.
2. The page lists each member who is not a linked Person yet.
   - A member with the same email as an existing Person links to that Person.
   - For every other member, choose **Add as a new Person** or **Link to** an Unlinked Person.
     A linked Person keeps all their Contracts, Allocations and Time off.
3. Select **Import**. The result shows how many People Headroom added, linked and updated.

- A new Person gets their name, email and photo from Microsoft, and a Contract of 8 hours, Monday to Friday, from today.
- The import also updates the name, email and photo of every linked member.
- The import lists linked People who are no longer in the group. It does not change them. Set an end date if they left.
- The import page is valid for 30 minutes. After that, select **Import from Entra ID** again.

## Add a Person

Use the **Add a Person** box at the top of the page.

1. Enter the name. You do not enter an email. The Person is an Unlinked Person, for example a future hire.
   They cannot log in until the import links them to their Microsoft account.
2. Enter **Starts on**, the start date of the first Contract. The default is today.
3. Choose the **Hours**: 8 h Monday to Friday (the default), 4 days, half time or 0 h.
   For other hours, select the hours in the new row afterwards and edit the Contract.
4. Tick **Planner** if the Person must be a Planner.
5. Select **Add Person**. **Add Person** stays disabled until the name and the start date are filled in.
   The Person shows in **New and starting soon** and in **Everyone**.

## Details card

- **Edit name** changes the name of an Unlinked Person.
  A linked Person logged in or came from the import. Microsoft gives their name and email at each login and import, so the button is disabled.
- The Planner checkbox gives or removes the Planner right. Any Planner can do this, also for themselves.
- The last Planner who can log in cannot lose the flag, get an end date, or be deleted. Make another Person a Planner first.
- The card shows the hours that apply now.

## Contracts card

- The table shows From, To, the hours from Monday to Sunday, and the hours each week.
- The **Edit Contract** and **Delete Contract** icons change a row. **+ Contract** adds a Contract from a date.
- You can change Contracts in the past.
- Two Contracts of one Person cannot start on the same day.
- A Contract cannot start after the end date. Use Rehire for that.
- A Person always keeps at least one Contract.

## Employment card

The card explains the status in a sentence. It shows the last change and who made it. It has these buttons:

- **Set end date** or **Change end date**. A dialog shows the last working day, the day the login stops,
  and the records that Headroom cuts:
  Allocations, Time off and Contracts after the end date.
  Allocations and Time off are deleted or shortened. Contracts that start after the end date are deleted.
  This also applies to Allocations of Archived Projects.
  Records that an earlier end date cut do not come back.
  You cannot set an end date before the first Contract. Delete the Person instead.

  ![The Set end date dialog with the records that Headroom cuts](images/people-end-date.png)

- **Remove end date.** Possible while the end date is today or later. After that, use Rehire.
- **Rehire.** For a Person who has left. The dialog asks for a return date and Contract hours.
  Headroom adds a Contract with 0 hours for the gap, adds the new Contract from the return date,
  and clears the end date. This works for employees and freelancers.
  A freelancer between engagements has an end date, so they cannot log in. Capacity is 0 in the gap.
- **Delete.** Removes the Person at any time, also before the end date.
  The dialog shows what goes, for example "3 Contracts, 41 Allocations and 12 Time off".
  Delete also removes the Access tokens and Connections of the Person.
  Headroom sends a deleted Event for each removed Allocation and Time off, with no name and no email.
  It also blanks the name and email inside stored Webhook Events.
  Past Utilisation and Project hours drop. You cannot undo a Delete.
  Other records keep the id in "Last changed by". The Employment card then shows "a deleted Person".
  Headroom also deletes a Person by itself 12 months after the end date.
