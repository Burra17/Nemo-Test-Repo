> # ⚠️ ÖVNINGSBRANCH – SÅRBAR MED FLIT
>
> Den här branchen (`exercise/vecka-3-holes`) innehåller **medvetet inbyggda säkerhetshål**.
> Den är ett övningsmål för vecka 3 ("Tänk som en angripare"). **Kör bara lokalt. Deploya aldrig.**
> Lägg aldrig riktig data här. Läs `docs/vecka-3-las-mig-forst.md` innan du börjar.

# Fullstack Starter: .NET 10 API + React

A small, honest fullstack app to practise on: a todo list with a .NET 10 Web API backend and a
React (Vite + TypeScript) frontend. It is used in the course **Objektorienterad programmering, avancerad**
at NBI/Handelsakademin.

Click **Use this template → Create a new repository** to get your own copy.

## What's inside

```
backend/
  Starter.slnx
  Starter.Api/          .NET 10 Web API (controllers → service → repository → EF Core + SQLite)
  Starter.Tests/        xUnit: unit tests (fake repository) + integration tests (real API in memory)
  Starter.Benchmarks/   BenchmarkDotNet: measures the work-list sorting
frontend/               React 19 + Vite + TypeScript, Vitest, Prettier, oxlint
```

The request flow, from click to database:

```
React (TodosPage) → fetch → TodosController → TodoService → ITodoRepository → EF Core → SQLite
```

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node.js 22+](https://nodejs.org/).

**Backend** (http://localhost:5069)

```bash
cd backend
dotnet run --project Starter.Api
```

The SQLite database file `starter.db` is created automatically on first start.

**Frontend** (http://localhost:5173)

```bash
cd frontend
npm install
npm run dev
```

If your API runs on another port, copy `frontend/.env.example` to `frontend/.env.local` and change `VITE_API_URL`.

## Quality checks

| What | Backend | Frontend |
|---|---|---|
| Build | `dotnet build Starter.slnx` | `npm run build` |
| Tests | `dotnet test Starter.slnx` | `npm test` |
| Formatting | `dotnet format Starter.slnx --verify-no-changes` | `npm run format:check` |
| Lint | (compiler warnings) | `npm run lint` |

Right now **nothing runs these checks automatically**. Making GitHub do that on every Pull Request is the
first exercise of the course.

## Endpoints

All `/api/todos` endpoints read the caller's team from the `X-Team` request header (week 3). A
missing header falls back to the `utveckling` team. Real login arrives in week 4.

| Method | URL | Result |
|---|---|---|
| GET | `/health` | `200 { status: "ok" }` |
| GET | `/api/todos` | `200` list of todos |
| GET | `/api/todos/search?q=` | `200` todos whose title matches |
| POST | `/api/todos` | `201` created todo, `400` if the title is empty or too long |
| GET | `/api/todos/{id}` | `200` one todo, `404` if it doesn't exist |
| GET | `/api/todos/overdue` | `200` overdue todos with days late |
| GET | `/api/todos/stats` | `200` on-time / late / overdue counts and the on-time rate |
| PUT | `/api/todos/{id}` | `200` updated todo, `404` if it doesn't exist |
| PUT | `/api/todos/{id}/done` | `200` updated todo, `404` if it doesn't exist |
| DELETE | `/api/todos/{id}` | `200` deleted todo, `404` if it doesn't exist |

> The database schema changed in week 2. If the API fails to start or returns 500 after you pull, delete
> `backend/Starter.Api/starter.db` and start again (it is recreated automatically).

## Week 2: from requirement to number

- `docs/arendet.md`: the customer's request and bug report
- `docs/kravspec.md`: user stories, acceptance criteria, use case, non-functional requirements and metrics
- `docs/matning.md`: how the numbers were measured, and the results
- Every test is tagged with the requirement it proves: `dotnet test --filter "Krav=AK-2.1"`
- `Starter.Benchmarks/`: BenchmarkDotNet, `dotnet run -c Release --project Starter.Benchmarks`
- `perf/seed.mjs` + `npx autocannon`: load test of the API

## Week 4: who are you?

### Övning 1: hasha för hand

Testerna ligger i `Starter.Tests/Features/Auth/PasswordHashingTests.cs`:
`dotnet test --filter "FullyQualifiedName~PasswordHashingTests" --logger "console;verbosity=detailed"`

**Varför blir SHA-256-hasharna likadana och Identity-hasharna olika?**

SHA-256 har inget salt. Samma lösenord ger därför alltid samma hash, och två användare med samma lösenord får samma värde i databasen.
Ser angriparen en hash ser hen alltså samtidigt alla som har samma lösenord.

Identitys `PasswordHasher` slumpar ett nytt salt (16 byte) varje gång och blandar in det innan hashningen, så samma lösenord ger olika hash.
Saltet är inte hemligt: det sparas i själva hashsträngen. Början av strängen, `AQAAAAIAAYagAAAAE…`, är ett huvud som säger
formatversion 3, HMAC-SHA512, 100 000 varv (`0x186A0`) och saltlängd 16. Sedan kommer saltet och sist hashen.
Vid inloggning läser `VerifyHashedPassword` ut saltet och antalet varv ur den sparade strängen, hashar det inskrivna lösenordet
på exakt samma sätt och jämför. Därför godkänns lösenordet mot båda hasharna (testet `PasswordHasher_verifies_both_different_hashes`),
medan fel lösenord nekas.

**Vad hittar man om man söker på SHA-256-hashen av `password123`?**

Hashen är `EF92B778BAFE771E89245B89ECBC08A44A4E166C06659911881F383D4473E94F`. Den är känd och finns i färdiga uppslagstabeller
(rainbow tables) som direkt svarar `password123`. En osaltad hash av ett vanligt lösenord går alltså att "räkna tillbaka" genom att slå upp den,
och läcker databasen knäcks alla vanliga lösenord på en gång. Med ett eget salt per användare fungerar inga färdiga tabeller:
angriparen måste gissa om från början för varje användare.

**Hur lång tid tar 10 000 anrop, och varför är det långsamma bättre?**

| | 10 000 anrop | per anrop | gissningar per sekund |
|---|---|---|---|
| SHA-256 | 9 ms | ~0,001 ms | ~1 100 000 |
| `PasswordHasher` | 352 730 ms (~6 min) | ~35 ms | ~28 |

Identity är ungefär 39 000 gånger långsammare. Det långsamma skyddar framför allt när databasen redan har läckt:
då gissar angriparen offline på sin egen dator, och varken Lockout eller rate limiting hjälper. Varje gissning kostar då
35 ms i stället för en mikrosekund (och ett grafikkort klarar miljarder SHA-256 per sekund).
En vanlig användare loggar in en gång och märker inte 35 ms. Angriparen behöver miljontals gissningar och får betala för varje.

(Mätt en gång lokalt med 10 000 varv. I testet är det sänkt till 100 så att testsviten och CI inte blir långsamma.)

**Varför hashar vi i stället för att kryptera?**

Kryptering går åt båda hållen: med rätt nyckel får man tillbaka lösenordet, och nyckeln ligger ofta på samma server som databasen.
En hash är envägs och går inte att räkna tillbaka. Servern behöver aldrig veta lösenordet, bara kunna kontrollera det.

### Övning 2: ändra en token

Testerna ligger i `Starter.Tests/Features/Auth/AuthApiTests.cs` (`Me_*`). För hand: logga in som `anna@salj.test`,
avkoda payloaden i PowerShell, byt `"role":"Member"` mot `"role":"TeamLead"`, sätt ihop token med den gamla signaturen
och skicka den till `GET /api/auth/me`.

| Token | Svar från `/api/auth/me` |
|---|---|
| Oförändrad | `200 OK` `{"role":"Member","team":"salj"}` |
| `role` ändrad till `TeamLead` | `401 Unauthorized`, `WWW-Authenticate: Bearer error="invalid_token"` |
| Mer än 15 minuter gammal | `401 Unauthorized` |

**Vad kan en angripare se utan nyckeln?**

Allt i payloaden: `aud` och `iss` (vem token är till och från), `exp`, `iat` och `nbf` (när den går ut och skapades),
`sub` (användarens id), `role` och `team`. Payloaden är bara base64url-kodad, inte krypterad. Kodning är ett annat
sätt att skriva samma text, och vem som helst kan vända på det utan nyckel.

**Vilken statuskod fick jag, och varför?**

401. Signaturen är uträknad med HMAC-SHA256 över header + payload och den hemliga nyckeln `Jwt:Key`, som bara servern har.
När jag ändrar ett enda tecken i payloaden stämmer signaturen inte längre med innehållet, och för att räkna fram en ny
som stämmer behövs nyckeln. Servern kontrollerar signaturen på varje anrop och nekar.

Samma sak gäller `exp`: den som försöker förlänga sin token till år 2030 ändrar också payloaden, och signaturen slutar stämma.

**Vad är skillnaden mot X-Team-headern?**

`X-Team: ekonomi` var ett påstående som klienten skrev själv, och servern trodde på det. En token är ett påstående som
servern själv har skrivit under vid inloggningen. Klienten kan läsa det men inte ändra det.

**Vad händer om nyckeln läcker?**

Den som har `Jwt:Key` kan skriva ut egna tokens till vem som helst, med vilken roll och vilket team som helst, till exempel
`"role":"TeamLead","team":"ekonomi"`, och servern godkänner dem. Då måste nyckeln bytas direkt. Alla gamla tokens slutar
då gälla och alla får logga in igen. Att bara ta bort nyckeln ur repot räcker inte, den finns kvar i historiken och kan
redan vara kopierad. Därför ligger nyckeln i user-secrets (Övning 4).

**Vad får inte stå i en token?**

Inget som inte alla får läsa: lösenord, personnummer eller affärsuppgifter. I SKF-caset till exempel en kunds avtal,
priser eller vilka lager kunden har skickat in. Token ska bara säga vem du är och vad du får göra, inte bära data.

### Övning 4: hemligheter ut ur repot

- `Jwt:Issuer` och `Jwt:Audience` ligger i `appsettings.json`. De är inte hemliga.
- `Jwt:Key` (och `Seed:Password` för de lokala testanvändarna) ligger i user-secrets, i användarprofilen utanför repot.
  Det som committas är bara `<UserSecretsId>` i `Starter.Api.csproj`, ett id som pekar ut var hemligheterna ligger.
- `JwtOptions` binds från `Jwt`-sektionen med `ValidateOnStart`: saknas nyckeln eller är den kortare än 32 byte vägrar
  appen starta med felet *"Jwt:Key saknas eller är kortare än 32 byte. Sätt den med dotnet user-secrets."*
  Testerna i `JwtKeyStartupTests` bevisar det för tom nyckel, 31 byte (nekas) och exakt 32 byte (godkänns).
- Testerna använder egna testnycklar som sätts i testfabrikerna, aldrig i `appsettings.json`.

Kom igång efter en ny klon:

```powershell
cd backend/Starter.Api
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($b))
dotnet user-secrets set "Seed:Password" "<valfritt lokalt testlösenord, minst 12 tecken>"
```

**Gitleaks:** `gitleaks git . --redact --verbose` på hela historiken (94 commits, 2026-11-30): *no leaks found*.
Inget behövde tas bort. Nyckeln har aldrig legat i en fil i repot, den skapades direkt i user-secrets.
Hade Gitleaks hittat en riktig nyckel hade det inte räckt att ta bort den i en ny commit: den finns kvar i historiken
och kan redan vara kopierad, så nyckeln måste bytas.

### Övning 5: inloggning i React

- `/login` har fält för e-post och lösenord och visar alltid samma "Fel e-post eller lösenord." (`LoginPage.test.tsx`).
- Token ligger bara i minnet (`session.ts`). Efter en omladdning måste man logga in igen.
- Alla anrop går via `apiFetch`, som sätter `Authorization: Bearer …`. En 401 *med* token tömmer sessionen och skickar till
  `/login`. En 401 *utan* token är formulärets "fel uppgifter" och stannar kvar (`apiClient.test.ts`).
- Team-väljaren är borta. Teamet och rollen visas från `GET /api/auth/me`. Todos läser fortfarande `X-Team` i backend
  tills Övning 9, så listan visar team `utveckling` fram till dess.

### Övning 7–10: vad får du göra?

- **Övning 7:** policyn `CanDeleteTodos` kräver rollen TeamLead och sitter på `DELETE /api/todos/{id}`. Member får 403,
  TeamLead får 204.
- **Övning 8:** en fallback-policy kräver inloggning för allt. Bara `POST /api/auth/login`, `POST /api/auth/register`
  och `GET /health` är öppna (`[AllowAnonymous]` / `.AllowAnonymous()`).
  **Det här var öppet och borde inte ha varit det:** alla `/api/todos`-endpoints. Utan token och utan `X-Team` föll
  `TeamContext` tillbaka på team `utveckling`, så vem som helst kunde läsa, skapa, ändra och radera Utvecklings
  uppgifter utan att logga in.
- **Övning 9:** `TeamContext` läser claimet `team` ur den verifierade token. `X-Team` ignoreras helt och är borttagen ur
  CORS. Teamfiltret ligger i varje databasfråga i `TodoRepository`. Rate limitern på sökningen räknar nu per användare
  (`sub`) i stället för per `X-Team`, som anroparen själv kunde byta för att få en ny kvot.
- **Övning 10:** testmatrisen finns i `TodoAccessTests` och loggar in på riktigt via `LoggedInAs(email)`:

| # | Anrop | Vem | Svar |
|---|---|---|---|
| 1 | `GET /api/todos` | utan token | 401 |
| 2 | `GET /api/todos` | Sälj, Member | 200, bara Säljs uppgifter |
| 3 | `GET /api/todos/201` (Ekonomi) | Sälj, Member | 404 |
| 4 | `DELETE /api/todos/{sälj-id}` | Sälj, Member | 403, uppgiften finns kvar |
| 5 | `DELETE /api/todos/{sälj-id}` | Sälj, TeamLead | 204, uppgiften är borta |
| 6 | `DELETE /api/todos/201` (Ekonomi) | Sälj, TeamLead | 404, finns kvar för Ekonomi |

**Mutationstest:** med team-filtret borttaget ur `TodoRepository` blev 9 tester röda. Rad 2 och 3 blev bara röda när de
kördes ensamma: i hela körningen hann rad 6 först radera Ekonomis lönekörning (det var ju just det felet), och sedan
fanns den inte kvar att läcka. Testerna i en klass delar databas, så ett mutationstest ska läsas med det i minnet.

**Bryt dig in igen** (curl mot den lokala appen, 2026-12-02, inloggad som `anna@salj.test` (Member) och
`lead@salj.test` (TeamLead)):

| | Attack | Svar | Varför |
|---|---|---|---|
| A | `GET /api/todos` utan token | 401 | Fallback-policyn kräver inloggning |
| B | Säljs token + `X-Team: ekonomi` | 200, bara Säljs uppgifter (101–103) | Headern ignoreras, teamet kommer från token |
| C | Token där jag själv ändrat `team` till `ekonomi` | 401 | Signaturen stämmer inte med den ändrade payloaden |
| D | `GET /api/todos/201` (Ekonomi) som Member | 404 | Fel team, och 404 avslöjar inte att uppgiften finns |
| D | `PUT /api/todos/201/done` som Member | 404 | Samma sak |
| D | `DELETE /api/todos/201` som Member | 403 | Rollen kontrolleras först. Member får 403 på alla id, så inget läcker |
| D | `DELETE /api/todos/201` som TeamLead i Sälj | 404 | Rätt roll men fel team |
| E | `DELETE /api/todos/101` (Sälj) som Member | 403 | Rätt team men fel roll |
| F | Token som är 16 minuter gammal | 401 | `exp` har passerat (15 min + 30 s `ClockSkew`). Samma token gav 200 direkt efter inloggningen |

Alla rader gav rätt statuskod, så inget nytt hål hittades.

### Övning 11: mass assignment vid registrering

`RegisterRequest` har bara `Email`, `Password` och `InviteCode`. Servern väljer team från inbjudningskoden och ger alltid
rollen Member. Skickar man med `"role": "TeamLead"`, `"teamId": 2` och `"team": "ekonomi"` kastas fälten tyst bort,
och testet `Register_with_extra_role_and_team_fields_still_gives_a_member_in_the_invite_codes_team` bevisar att
token ändå säger `Member` och `salj`.

**Mutationstest:** med `string? Role` tillagt i `RegisterRequest` och `request.Role ?? Roles.Member` i controllern blev
testet rött (`TeamLead`). Det är precis det misstaget mass assignment handlar om: en DTO som tar emot mer än den borde,
och kod som litar på det.

### Övning 12: refresh tokens som roteras (VG)

Login svarar med `{ accessToken, expiresAt, refreshToken }`. Access token gäller 15 minuter och skickas med varje anrop.
Refresh token används bara mot `POST /api/auth/refresh` för att få ett nytt par.

- **Bara en hash sparas.** Tabellen `RefreshTokens` har `TokenHash` (SHA-256), aldrig råvärdet. Läcker databasen går
  tokens inte att använda. SHA-256 räcker här till skillnad från lösenord: en refresh token är 32 slumpade byte och
  går inte att gissa, hur snabb hashen än är.
- **Rotation.** Varje användning markerar token som använd (`UsedAt`) och ger en ny i samma kedja (`FamilyId`).
- **Återanvändning återkallar kedjan.** Dyker en redan använd token upp igen har någon en kopia. Servern kan inte veta
  vem som är tjuven, så hela kedjan återkallas och båda måste logga in med lösenord igen.
- **Absolut livslängd.** Kedjan dör 7 dagar efter inloggningen. Rotation förlänger den inte, så en stulen kedja kan inte
  hållas vid liv för evigt.
- **Logout** (`POST /api/auth/logout`) återkallar kedjan och svarar alltid 204, så svaret avslöjar inte om token fanns.
  Access token fungerar till den går ut (högst 15 minuter), eftersom servern inte sparar något om den.
- Okänd, utgången, återkallad och använd token ger samma tomma 401.

Testerna i `RefreshTokenTests`: lyckad rotation, återanvänd token (nekas, och även den nya i kedjan dör), gränsvärdet
(fungerar efter 6 dagar, nekas efter 8) och logout. **Mutationstest:** utan återkallning av kedjan blev
återanvändningstestet rött, och med 7 nya dagar vid varje rotation blev gränsvärdestestet rött.

Lokalt: databasen skapas med `EnsureCreated`, inte migrations, så ta bort `backend/Starter.Api/starter.db` en gång för att
få den nya tabellen.

### Övning 13: tak för inloggningsförsök (VG)

Rate limitern `"auth"` sitter på `login` och `register`: 5 försök per minut **per IP-adress** (konfigurerbart med
`RateLimiting:AuthPermitLimit`). Per IP och inte en gemensam kvot, annars kan en angripare låsa ute alla från
inloggningen med fem dåliga anrop i minuten. Testet `AuthRateLimitTests` visar att det sjätte försöket ger 429 med
`Retry-After`, och blev rött när `[EnableRateLimiting("auth")]` togs bort. Lokalt med curl (sex fel lösenord i rad):

```
401 401 401 401 401 429
```

**Vad skyddar rate limitern mot som Identitys Lockout inte skyddar mot?**
Lockout räknar fel per konto. Vid credential stuffing provar angriparen ett eller några lösenord på många olika konton,
så inget enskilt konto når fem fel och Lockout märker ingenting. Rate limitern räknar alla försök från samma avsändare,
oavsett konto. Lockout kan dessutom användas mot en användare: den som skriver fel lösenord fem gånger på Annas konto
låser ute Anna. Rate limitern stoppar angriparen själv i stället.

Bakom en proxy i drift (till exempel Azure) måste `ForwardedHeaders` slås på, annars ser alla anrop ut att komma från
proxyns adress och delar på samma kvot.

### Vecka 4: vad överraskade mig?

Det som överraskade mig mest var att ett tak på tre inloggningsförsök per minut kan kringgås genom att skicka hundra
gissningar i en enda förfrågan (GraphQL-batchning), och att en stulen token som bara gäller i 15 minuter ändå kan leda
till ett permanent kontoövertagande om API:t låter en byta e-post utan att ange lösenordet.
Fel e-post och fel lösenord ska ge samma svar, annars kan angriparen först ta fram en lista över riktiga konton. Vår login
gör så, men `register` avslöjar fortfarande om en e-post redan finns, och en okänd e-post svarar snabbare eftersom ingen
hash räknas ut.
Vår Lockout efter fem försök per konto stoppar inte credential stuffing, där varje konto bara får ett försök, och en token
som aldrig går ut fungerar för alltid när den väl är stulen, eftersom servern inte har någon lista att stryka den från.
Därför gäller våra tokens bara i 15 minuter.

([OWASP API2:2023 Broken Authentication](https://owasp.org/API-Security/editions/2023/en/0xa2-broken-authentication/))

## Week 5: det fungerar på min dator

### Övning 3: liten, utan skal och inte root

| Image | Storlek |
|---|---|
| `mcr.microsoft.com/dotnet/sdk:10.0` (bygget) | 1,31 GB |
| `mcr.microsoft.com/dotnet/aspnet:10.0` (vanlig runtime, utan app) | 351 MB |
| `starter-api:dev` (chiseled-extra + appen) | 301 MB |

Processen kör som UID 1654 (`docker top api`), och `docker exec -it api sh` ger `executable file not found`.
Vi använder `aspnet:10.0-noble-chiseled-extra`, eftersom vanlig chiseled saknar tidszoner och appen då kraschar på
`Europe/Stockholm`.

### Övning 5: frontend i container

`starter-web:dev` (nginx-unprivileged) är 90 MB. Inloggningen går till `http://localhost:8080/api/auth/login` med
`Access-Control-Allow-Origin: http://localhost:8081`. Byggd med `VITE_API_URL=http://api:8080` når anropet aldrig
fram: koden körs i webbläsaren, som inte kan slå upp containernamnet `api` (bara "provisional headers", inget svar).

### Övning 6: Twelve-Factor Config

1. Konfiguration är det som skiljer sig mellan miljöer, till exempel databasens adress, Jwt-nyckeln och API:ts adress.
2. Den ska ligga i miljön och inte i koden, så att samma image kan köras i alla miljöer utan att byggas om, och så att
   hemligheter aldrig hamnar i repot.
3. Vite bryter mot regeln, eftersom `VITE_API_URL` bakas in i JavaScript-filerna när frontend-imagen byggs, så imagen
   måste byggas om för varje adress. Det är okej, eftersom frontendens kod ändå körs i webbläsaren och kan läsas av vem
   som helst: där får inget hemligt finnas, bara publika adresser.

([The Twelve-Factor App: Config](https://12factor.net/config))