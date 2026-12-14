# n20-blog

Personal blog for n20.space, in .NET 10 Blazor.

- Readers get statically rendered pages: no WebSocket, so any replica answers any request.
- Publishing (milestone 4) lives under `/admin`, behind Cloudflare Access.
- Runs as a non-root chiseled container on port 8080, with `/healthz` (liveness) and `/readyz` (readiness).

## Develop

```sh
dotnet test
dotnet run --project src/Blog.Web
helm unittest charts/n20-blog
```

## Release

Push a tag `vX.Y.Z`. CI publishes `ghcr.io/n20amaral/n20-blog:X.Y.Z` and the chart
`oci://ghcr.io/n20amaral/charts/n20-blog` at `X.Y.Z`; the page footer shows `vX.Y.Z`.
