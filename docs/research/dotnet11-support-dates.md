# .NET 10, 11 and 12 support dates (Pauwelz/headroom#171)

Date of research: 2026-12-13. Map: #170.

Tags: [docs] = Microsoft primary source. [inferred] = derived from a stated policy, not a stated date.

## Answer

- .NET 10 (LTS): released November 11, 2025. End of support November 14, 2028. [docs]
- .NET 11 (STS): released November 10, 2026. End of support November 14, 2028. [docs]
- .NET 12: no release date is published. The policy says a new major release ships every November. [docs] Expected release: November 2027. [inferred]
- .NET 12 is an even release, so it should be LTS with three years of support. [docs] If it ships November 2027, end of support falls around November 2030. [inferred]

## Sources

1. Microsoft support policy page, .NET (Core) support policy. Last updated December 8, 2026. [docs] https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core
   - Supported table: .NET 11 STS, released November 10, 2026, end of support November 14, 2028. .NET 10 LTS, released November 11, 2025, end of support November 14, 2028.
   - Policy text: LTS gets three years. STS gets two years. Even numbers are LTS, odd numbers are STS.
   - Policy text: "A new major release of .NET is published every year in November." The page names no .NET 12 date.

2. dotnet/core release notes index (main branch, read 2026-12-13). [docs] https://github.com/dotnet/core/blob/main/release-notes/releases-index.json
   - .NET 11.0 STS, EOL 2028-11-14. .NET 10.0 LTS, EOL 2028-11-14. No .NET 12 entry.

3. dotnet/core release notes README (main branch, read 2026-12-13). [docs] https://github.com/dotnet/core/blob/main/release-notes/README.md
   - Table matches source 1. .NET 10.0 release date links to the .NET 10 announcement blog post.

4. dotnet/core release-notes folder listing (GitHub API, read 2026-12-13). [docs] https://github.com/dotnet/core/tree/main/release-notes
   - Folders run from 1.0 to 11.0. No 12.0 folder exists.

## Notes

- Earlier secondary articles gave November 9, 2028 for .NET 11 in one case. Primary sources say November 14, 2028. Use November 14.
- Secondary articles state .NET 12 dates. None cite a primary source. Do not use them.
- .NET 9 and .NET 8 reach end of support November 10, 2026. [docs] This is already past for the date of research.
