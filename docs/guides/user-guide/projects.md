# Projects page

The page lists Clients with their Projects on the left. The detail panel for the selected Project is on the right.

![The Projects page with the Website Project selected](images/projects.png)

- Each Project row shows a status swatch, the name and when its last Allocation ends: "until 2027-01-23" or "ended 2026-11-03".
  The year shows when it is not this year.
- A Client group collapses. A search match opens its group.
  When a filter hides Projects of a Client, the group shows how many are left, for example "2 of 5".
- Search finds a Client or a Project name.
- The **Status** filter: Active (Tentative and Confirmed, the default), Tentative, Confirmed, Archived, All.
- **Hide ended** is on by default. An ended Project is a Project whose last Allocation is before today.
- The detail panel shows the Client, the Project name, the status, the dates and the number of People.
  **Open the Schedule** opens the Schedule view.
- Under that is a timeline of the Project, from its first to its last Allocation, with the months on top.
  Each Person has one row, and each Allocation is a bar with its percentage.
  Point at a bar to see its dates. People are in order of their first Allocation.
  A teal line marks today.

Allocations are read-only here. Planners change Allocations only in the Schedule view.

People who are not Planners see the same page, read-only.
They also get **Only my Projects**, and their own row is highlighted.

## Planners: manage Clients and Projects

- **+ Client** adds a Client. A Client has only a name.
- **+** on a Client group adds a Project for that Client. Give the name and a status, Tentative or Confirmed.
- The status control sets Tentative, Confirmed or Archived.
  An Archived Project shows **Unarchive**, which sets it to Confirmed.
- The menu of a Project has **Rename**, **Move to another Client** and **Delete**.
  In **Move to another Client**, type in the **Client** field to search the Clients.
  Delete also deletes the Allocations of the Project. A dialog shows how many.
- The menu of a Client has **Rename** and **Delete**. You can delete a Client only when it has no Projects.
- Names stay unique. A Client whose Projects are all Archived is not in the pickers.

