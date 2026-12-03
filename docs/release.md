# Preview release checklist

Current candidate: 0.1.0-preview.2. Do not publish until the maintainer approves
the collective review and parent CatHerder integration.

## Verify the candidate

1. Build with the .NET 11 SDK: `bash scripts/verify-package.sh`.
2. Check GitHub Actions for a clean build, offline tests, integration-test skips,
   package inspection and independent install.
3. Review the public API and compatibility changes in CHANGELOG.md.
4. Run the credential-gated live tests with an approved Gemini model and budget.
   Validate the required-tool and seed mapping, streaming, hosted content and
   continued function results. Verify GenerateContent and hosted files separately.
5. In the parent CatHerder repository, update the submodule pointer and verify its
   central package graph, build, tests, transcript persistence and runtime paths.
   Review migration of old informational hosted-tool records.
6. Confirm NuGet owner/reservation, MIT license approval and version availability.
   Approve release notes and tag only after review.

## Publish only after approval

From a clean, verified commit, create the package using the release configuration.
If the maintainer authorizes publication, use the exact verified artifact:

```bash
dotnet nuget push artifacts/packages/CatHerder.Agents.AI.Gemini.0.1.0-preview.2.nupkg \
  --source https://api.nuget.org/v3/index.json --api-key "$NUGET_API_KEY"
```

Do not commit credentials. Do not reuse a published package version.
Use prerelease versions for behavior/API changes until a stable contract is approved.
No publish workflow is configured. CI builds and uploads artifacts only.
