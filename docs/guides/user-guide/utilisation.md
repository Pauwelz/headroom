# Utilisation report

Utilisation is allocated hours divided by Capacity.
Allocated hours include Confirmed, Tentative and Archived Allocations.
Everyone sees the whole report, read-only. Your own row is in bold.

- The page shows one calendar year. It opens on the current year.
  Select the arrows to go to the previous or next year.
  Past days, weeks and months are faded. The current one has an outline.
- Use the **Day / Week / Month** switch to choose the size of a cell. **Week** is the default.
  A view loads the first time you select it. Loaded views stay while the page is open.
  - **Day**: one thin cell for each day, without a gap. The view scrolls sideways when the screen is too narrow.
    The Person names stay in view. A weekend day, public holiday, Company day off and Time off day each have their own colour.
  - **Week**: one cell for each ISO week. The cells grow to fill the page width.
  - **Month**: 12 wide cells. Each cell shows its Utilisation as a percentage.

![The Utilisation heatmap with the breakdown of one cell](images/utilisation.png)

- People are rows. Days, weeks or months are columns. The first row is **All People**. The last column, **Year**, is the Utilisation of the whole year. It has no breakdown.
- The cells grow to fill the page width, so the whole year fits. The Person names stay in view when you scroll.
- A week belongs to the month of its Thursday. A line marks the start of each month.
  The first and last week of the year count all seven days, also when some days are in the next or the previous year.
- Hover over a cell for the Person, the day, week or month, the hours, the Capacity and the Utilisation.
- Select a cell for its breakdown under the grid. The title names the Person and the day, the week or the month. The cell gets an outline. The data is already loaded, so the breakdown shows at once.
  The breakdown shows:
  - contract hours, minus public holidays, Company days off and Time off, which gives the Capacity;
  - the hours for each Project, with its Client and status, and the Allocated total;
  - the Utilisation, the Tentative share and the over-allocated days.
- Each cell is a button. Use the keyboard to reach a cell and press Enter to show its breakdown.
- A cell with no Capacity shows the reason: weekend (Day view), Time off, public holiday, Company day off, or no Contract.

| Utilisation | Meaning |
| --- | --- |
| Below 75% | Under-used |
| 75% to 90% | Ideal (green) |
| Above 90% to 100% | High (amber) |
| Above 100% | Over-allocated (red) |
| No Capacity | Hatched (Time off), shaded (weekend, public holiday or Company day off) or grey (no Contract) |

**All People** is the sum of allocated hours divided by the sum of Capacity.
