# Browser tests

They open the built portal in a browser, with the API and PostgreSQL behind it (ADR-0143). `BROWSER=webkit npm test`
tries it as an iPhone would (ADR-0172).

`bash in-container.sh` runs them in Playwright's own image, which has every browser and what it needs. CI does the same
(ADR-0268). It needs Docker on Linux, and passes its arguments on: `bash in-container.sh signin`. Without Docker, install the
browser first with `npx playwright install --with-deps webkit`, or `chromium`.

Files named `*.review.cjs` run afterwards, with `Moderation:ReviewBeforePublication` set to `NewPublishers`, which is the
setting recommended for the launch (ADR-0259). `npm run test:review` runs only those.

`accessible(page)` in `helpers.cjs` looks for what somebody with a screen reader, or who sees colours badly, would stumble
over (ADR-0264). A test of a new page calls it once the page shows its content.

```bash
export ConnectionStrings__Postgres="Host=localhost;Database=diyarak_browser;Username=postgres;Password=..."
P=src/Integrations/Diyarak.Platform.Persistence.PostgreSql
dotnet tool restore
dotnet build src/Hosts/Diyarak.Api -c Release
dotnet ef database update --project $P --startup-project $P --configuration Release --no-build

cd src/Frontend/Diyarak.Portal
npm ci && NEXT_OUTPUT=standalone npm run build
cp -r .next/static .next/standalone/.next/ && cp -r public .next/standalone/

cd ../../../tests/Browser
npm ci && bash in-container.sh
```

Use a database of its own: the tests add accounts and listings, and leave them there. After a failure,
`test-results/` holds screenshots and the log of the API.
To repeat them, run `npm test` again. With `--repeat-each` the test of the agency fails, because its
moderator then asks for more sign-in codes than one number may.
