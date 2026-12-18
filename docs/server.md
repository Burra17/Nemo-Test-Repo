# En egen server (vecka 6)

Spår B: lokal server i Multipass (`starter-server`, Ubuntu 24.04, 2 CPU, 4 GB minne, 20 GB disk).
VM:ens adress var `10.97.0.88` (från `multipass info starter-server`) och blev `10.97.0.254` efter en omstart av datorn. Den nås bara från min egen dator. SSH frågade om den nya adressen, men fingeravtrycket var detsamma som i Övning 1 (`SHA256:X2d35yp...`), så det var samma server.

## Säkerhetsrapport

Sammanfattning av veckan. Bevisen finns i övningarna nedan.

**Så ser servern ut utifrån** (nmap, alla 65 535 TCP-portar, Övning 11):

| Port | Status | Vad |
|---|---|---|
| 22 | öppen | SSH, bara med nyckel |
| 80 | öppen | Caddy, enda vägen in till appen |
| alla andra | `filtered` | ufw kastar paketen. Databasen, Redis, api och web syns inte |

**Veckans checklista:**

| Krav | Status | Bevis |
|---|---|---|
| Inloggning med nyckel | ✅ | Övning 1–2 |
| Lösenord och root avstängda | ✅ | `00-starter.conf`, `Permission denied (publickey)` (Övning 2) |
| nmap visar bara 22 och 80 (spår B) | ✅ | Övning 11 |
| `/health` över HTTPS | ✅ | tunnel, certifikat från WE1 (Övning 5) |
| Inga hemligheter i repot | ✅ | bara `.env.example` med tomma värden |
| `.env` har rättigheterna 600 | ✅ | `-rw------- 1 deploy deploy ... /opt/starter/.env`: bara deploy kan läsa och skriva |
| merge → GHCR → servern utan inloggning | ✅ | publish-jobbet och deploy-timern (Övning 6–8) |
| Rollback gjord | ✅ | `IMAGE_TAG=<SHA>`, några sekunder (Övning 10) |
| Säkerhetsheaders, inga versionsnummer | ✅ | Övning 12 |
| Automatiska säkerhetsuppdateringar | ✅ | `unattended-upgrades` (Övning 12) |
| Databasen bara via SSH-tunnel (VG) | ✅ | `127.0.0.1:1433`, SSMS genom tunneln (Övning 13) |

**Risker som finns kvar:**

1. **Bara HTTP fram till tunneln.** I spår B finns ingen domän och därför ingen HSTS. Okej på en lokal VM, inte i riktig drift.
2. **Appen ansluter som `sa`.** Det är databasens superanvändare. I riktig drift får appen en egen användare med bara de rättigheter den behöver.
3. **Redis saknar lösenord.** Okej bara så länge porten aldrig publiceras; Övning 11 visar vad som händer annars.
4. **Images för databasen, Redis och Caddy** uppdateras inte av `unattended-upgrades`. Det kräver en ny tagg i compose och en ny `pull`.
5. **DNS i Hyper-V kan hänga sig** (hände i Övning 12). Då står timern still utan att larma, och hälsokontrollen märker det inte eftersom den gamla versionen fortfarande svarar.

**Över jul:** servern stängs av med `multipass stop starter-server`. Ingen övervakar den, och en server som ingen tittar på ska inte stå igång. Allt finns kvar (volymer, `.env`, images). Efter jul: `multipass start starter-server`, kontrollera IP-adressen med `multipass list`, och `unattended-upgrades` installerar det som har kommit under tiden.

## Övning 1: En server och en nyckel

Servern är x86-64 med knappt 4 GB minne och 19 GB disk, så SQL Server kan köra där:

```text
ubuntu@starter-server:~$ whoami; hostname; uname -m; free -h; df -h /
ubuntu
starter-server
x86_64
               total        used        free      shared  buff/cache   available
Mem:           3.8Gi       1.2Gi       147Mi        28Mi       2.8Gi       2.7Gi
Swap:             0B          0B          0B
Filesystem      Size  Used Avail Use% Mounted on
/dev/sda1        19G  7.4G   11G  41% /
```

Serverns eget fingeravtryck, som jag jämförde med det ssh visade första gången jag loggade in:

```text
ubuntu@starter-server:~$ sudo ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub
256 SHA256:X2d35ypUXf7qOhclOXKi1C50AEmgPZ2GyV2NTXZ7N5U root@starter-server (ED25519)
```

**Bevis med en annan nyckel:** en nyckel som servern inte känner till, skapad bara för testet och borttagen efteråt.

```text
PS C:\Users\andre> ssh -o IdentitiesOnly=yes -i "$env:TEMP\fel-nyckel" ubuntu@10.97.0.88
ubuntu@10.97.0.88: Permission denied (publickey).
```

**Var finns din privata nyckel, och vad händer om du tappar bort den?**

Den privata nyckeln ligger på min dator, i `C:\Users\andre\.ssh\id_ed25519`, och lämnar aldrig datorn. Servern har bara den publika nyckeln (`id_ed25519.pub`) i `~/.ssh/authorized_keys`. Den publika får alla se.

Tappar jag bort den privata nyckeln kommer jag inte in med SSH längre, eftersom lösenord är avstängt. Den privata går inte att räkna fram från den publika. En ny nyckel med `ssh-keygen` hjälper inte heller förrän den publika delen ligger i `authorized_keys` på servern, och dit behövs en annan väg in: i spår B `multipass shell starter-server`, i spår A leverantörens webbkonsol.

## Övning 2: Lås dörren

**Bevis efter:** filen jag lade till, och de inställningar sshd faktiskt använder:

```text
ubuntu@starter-server:~$ cat /etc/ssh/sshd_config.d/00-starter.conf
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin no
ubuntu@starter-server:~$ sudo sshd -T | grep -Ei "^(passwordauthentication|permitrootlogin)"
permitrootlogin no
passwordauthentication no
```

**Inloggning med lösenord:** servern nekar direkt, utan att ens fråga efter lösenordet.

```text
PS C:\Users\andre> ssh -o PubkeyAuthentication=no ubuntu@10.97.0.88
ubuntu@10.97.0.88: Permission denied (publickey).
```

deploy får inte använda sudo:

```text
deploy@starter-server:/opt/starter$ sudo ufw status
[sudo] password for deploy:
sudo: a password is required
```

**Varför börjar filnamnet med 00?**

sshd läser filerna i `/etc/ssh/sshd_config.d/` i bokstavsordning, och för de flesta inställningar gäller det **första** värdet den hittar. Med `00` läses vår fil före till exempel `50-cloud-init.conf`, som molnleverantörer och Multipass lägger in och som kan sätta `PasswordAuthentication yes`. Vår inställning vinner därför. Det är tvärtemot många andra program, där det sista värdet gäller, så jag kontrollerar resultatet med `sshd -T`.

## Övning 3: Brandvägg

```text
ubuntu@starter-server:~$ sudo ufw status
Status: active

To                         Action      From
--                         ------      ----
22/tcp                     ALLOW       Anywhere
80/tcp                     ALLOW       Anywhere
443/tcp                    ALLOW       Anywhere
22/tcp (v6)                ALLOW       Anywhere (v6)
80/tcp (v6)                ALLOW       Anywhere (v6)
443/tcp (v6)               ALLOW       Anywhere (v6)
```

**Bevis:** en tillfällig webbserver lyssnar på port 9000 (`python3 -m http.server 9000` på servern), men port 9000 är inte öppen i ufw. Från min dator:

```text
PS C:\Users\andre> curl.exe -m 5 http://10.97.0.88:9000
curl: (28) Connection timed out after 5000 milliseconds
```

Inget svar alls, inte ens "connection refused": ufw kastar paketet, så webbservern ser aldrig anropet.

**Vad är skillnaden mellan att en port är stängd och att inget lyssnar på den?**

**Ingen lyssnar:** paketet når servern, men inget program har porten öppen, så servern svarar direkt med "connection refused". Port 6379 i Övning 4 är ett exempel.

**Stängd i brandväggen:** paketet stoppas innan något program ser det. ufw kastar det utan att svara, så klienten väntar tills tiden går ut (`curl -m 5`). Det gäller port 9000, fast `python3 -m http.server` lyssnar där.

Skillnaden spelar roll: en port där ingen lyssnar blir öppen så fort någon startar ett program på den. En brandväggsregel skyddar även då.

## Övning 4: Docker på servern, och fällan

`compose.yaml` från vecka 5 publicerar portar för db, api och web:

```text
deploy@starter-server:/opt/starter$ docker compose -f compose.yaml ps
NAME            SERVICE   STATUS                    PORTS
starter-api-1   api       Up 41 seconds             0.0.0.0:8080->8080/tcp, [::]:8080->8080/tcp
starter-db-1    db        Up 51 seconds (healthy)   0.0.0.0:1433->1433/tcp, [::]:1433->1433/tcp
starter-web-1   web       Up 41 seconds             0.0.0.0:8081->8080/tcp, [::]:8081->8080/tcp
```

Från min dator, fast ufw bara släpper in 22, 80 och 443:

```text
1433 ÖPPEN
8080 ÖPPEN
8081 ÖPPEN
6379 stängd
```

`curl -m 5 http://10.97.0.88:8080/health` svarade `{"status":"ok"}`.

**Varför skyddade inte ufw port 1433? Vad är lösningen?**

`ports:` i compose får Docker att skriva egna regler direkt i iptables. Trafiken till en container vidarebefordras (FORWARD) och passerar aldrig de INPUT-regler som ufw sköter, så Dockers regler gäller före ufw. På en server med publik adress hade databasen stått öppen mot hela internet.

Lösningen är inte en ufw-regel till, utan att **inte publicera porten**: inga `ports:` på db, api och web. De pratar med varandra i compose-nätverket, och bara proxyn har 80 och 443 (`compose.server.yaml`). Behöver jag själv nå databasen publicerar jag den bara på `127.0.0.1` och går in via en SSH-tunnel (Övning 13).

## Övning 5: Reverse proxy och HTTPS

`compose.server.yaml` publicerar bara proxyns portar (80 och 443). Samma test från min dator:

```text
1433 stängd
8080 stängd
8081 stängd
6379 stängd
```

Bara proxyn har en pil (`0.0.0.0:80->80`, `0.0.0.0:443->443`). De andra visar bara sin interna port:

```text
deploy@starter-server:/opt/starter$ docker compose -f compose.server.yaml ps
NAME              SERVICE   STATUS                    PORTS
starter-api-1     api       Up 27 seconds             8080/tcp
starter-cache-1   cache     Up 27 minutes             6379/tcp
starter-db-1      db        Up 27 minutes (healthy)   1433/tcp
starter-proxy-1   proxy     Up 27 minutes             0.0.0.0:80->80/tcp, [::]:80->80/tcp, 0.0.0.0:443->443/tcp, [::]:443->443/tcp, 443/udp, 2019/tcp
starter-web-1     web       Up 27 minutes             8080/tcp
```

`/health` genom proxyn, från min dator. `Via: 1.1 Caddy` visar att svaret gick genom Caddy:

```text
PS C:\Users\andre> curl.exe -i http://10.97.0.88/health
HTTP/1.1 200 OK
Content-Type: application/json; charset=utf-8
Server: Kestrel
Via: 1.1 Caddy
X-Content-Type-Options: nosniff
X-Frame-Options: DENY

{"status":"ok"}
```

Efter lagningen registrerade jag `andre2@salj.test` med `curl` mot `/api/auth/register` genom proxyn och loggade in i webbläsaren. I Network-fliken går inloggningen till samma adress som sidan kom ifrån: `POST http://10.97.0.88/api/auth/login` gav `200 OK` (Remote Address `10.97.0.88:80`, `Via: 1.1 Caddy`), och sedan gick `me` och `todos` till samma adress. Förut gick den till `http://localhost:8080`, en annan origin än sidan på `:8081`.

**Tunneln:** `cloudflared tunnel --url http://localhost:80` på servern gav den tillfälliga adressen `https://pics-navigation-pad-pencil.trycloudflare.com`. Jag öppnade den på telefonen med wifi avstängt, alltså över mobildata utifrån, och appen visades med hänglås. Certifikatet är utfärdat av **WE1** (Google Trust Services), som Cloudflare använder. Det är Cloudflares certifikat och inte Caddys: HTTPS går mellan telefonen och Cloudflare, och tunneln för vidare trafiken till Caddy på port 80 i VM:en. Tunneln stängdes med Ctrl+C efteråt, så adressen fungerar inte längre.

### Fynd: registreringen gav 500 på servern

Första registreringen via proxyn gav `500`. API:ts logg (`docker compose -f compose.server.yaml logs api`) visade:

```text
System.InvalidOperationException: Role MEMBER does not exist.
   at Starter.Api.Features.Auth.AuthController.Register(RegisterRequest request) in /src/Starter.Api/Features/Auth/AuthController.cs:line 52
```

Rollerna skapades bara av `UserSeed`, som inte körs i Production. I containern är miljön Production, så rollerna fanns aldrig. Testerna kör som `Testing`, där seedern körs, så de märkte inget. Användaren hann dessutom sparas utan roll innan kraschen.

Lagning: rött test först (`RegisterInProductionTests`, Production utan `Seed:Password`), sedan `RoleSeed` som skapar rollerna vid varje start, i alla miljöer. Testanvändarna skapas fortfarande bara utanför Production.

**Varför behövs ingen CORS-inställning längre? Vilka tre saker kräver Caddy för att ordna certifikatet själv?**

CORS gäller bara när sidan och API:t har olika origin (protokoll, värd eller port). Förut kom sidan från `:8081` och API:t låg på `:8080`, två olika origins. Nu kommer både sidan och `/api/*` från samma adress genom proxyn, eftersom `VITE_API_URL` är tom. Webbläsaren ser ett same-origin-anrop och frågar inte efter några CORS-headers.

Caddy behöver tre saker för att ordna certifikatet själv:

1. Ett **domännamn** som `SITE_ADDRESS`, inte en IP-adress.
2. **DNS** som pekar domänen på serverns publika IP-adress, så att Let's Encrypt hittar rätt server.
3. **Port 80 och 443 öppna utifrån** och lediga för Caddy, så att Let's Encrypt kan kontrollera att jag styr domänen.

Volymen `caddy_data` måste också vara kvar, annars begärs nya certifikat vid varje start. I spår B har jag inget av de tre, därför står Cloudflare-tunneln för HTTPS.

## Övning 6: Image till GHCR

Jobbet `publish` i `.github/workflows/ci.yml` kör efter `CI OK`, bara vid push till veckans gren `exercise/vecka-6-server` (den servern kör, mitt `main` är tomt).

**På pull requesten ([#39](https://github.com/Burra17/Nemo-Test-Repo/pull/39))** kördes Detect changes, Backend, Frontend och CI OK, men `Publish images` var *Skipped*: en PR ska inte kunna publicera något.

**Efter merge** kördes `Publish images (api)` (32 s) och `Publish images (web)` (13 s), båda gröna.

**Packages:** `starter-api` och `starter-web` har taggarna `latest` och `67d963fd337b83f9eec4e9442cdd751d60f175bc`, som är merge-committen för PR #39. Paketen blev publika direkt: de är kopplade till repot med etiketten `org.opencontainers.image.source`, och repot är publikt.

**Bevis:** hämtat på servern, som aldrig har loggat in på ghcr.io:

```text
ubuntu@starter-server:~$ sudo docker pull ghcr.io/burra17/starter-api:latest
latest: Pulling from burra17/starter-api
...
Digest: sha256:b00d553bca2712b622cc7c10ee4066a4f9a889b2c7e5eeeed1ce2a3903eaaae5
Status: Downloaded newer image for ghcr.io/burra17/starter-api:latest
ubuntu@starter-server:~$ sudo docker pull ghcr.io/burra17/starter-web:latest
latest: Pulling from burra17/starter-web
...
Digest: sha256:63efe3362b19d5255f16708ab01573a524e7c147098ef4ab7877b99935c6a254
Status: Downloaded newer image for ghcr.io/burra17/starter-web:latest
```

De flesta lager var `Already exists`: basimagerna (aspnet och nginx) fanns redan på servern sedan den byggde själv i måndags. Bara lagren med vår egen kod hämtades.

**Vad får `GITHUB_TOKEN` göra i jobbet, och var bestäms det?**

Bara det som står under `permissions:` i workflowen. Högst upp i `ci.yml` står `contents: read`, så alla jobb får bara läsa koden. Jobbet `publish` har egna `permissions:` med `contents: read` och `packages: write`: den får läsa koden och skriva paket till GHCR, men inte pusha kod, ändra issues eller röra andra repon. Ett jobb med egna `permissions:` ersätter standardvärdet helt, så allt som inte står där är `none`.

Jag har aldrig skapat token själv. GitHub skapar den vid varje körning, och den slutar gälla när jobbet är klart, så en läckt token går inte att återanvända senare.

## Övning 7: Servern hämtar i stället för att bygga

`compose.server.yaml` har `image: ghcr.io/burra17/starter-api:${IMAGE_TAG:-latest}` (och samma för web) i stället för `build:` ([#40](https://github.com/Burra17/Nemo-Test-Repo/pull/40)). På servern, som deploy:

```text
deploy@starter-server:/opt/starter$ time docker compose -f compose.server.yaml pull
 ✔ Image ghcr.io/burra17/starter-web:latest         Pulled    2.6s
 ✔ Image ghcr.io/burra17/starter-api:latest         Pulled    6.0s
real    0m6.121s

deploy@starter-server:/opt/starter$ time docker compose -f compose.server.yaml up -d
 ✔ Container starter-db-1    Healthy    0.5s
 ✔ Container starter-api-1   Started    0.6s
 ✔ Container starter-web-1   Started    0.4s
real    0m0.884s
```

Pull + up tog **7 sekunder**. `up -d --build` i måndags tog flera minuter, eftersom servern körde `dotnet restore`, `dotnet publish` och `npm ci` själv.

```text
deploy@starter-server:/opt/starter$ docker compose -f compose.server.yaml images
CONTAINER           REPOSITORY                       TAG                 IMAGE ID            SIZE
starter-api-1       ghcr.io/burra17/starter-api      latest              1f9c52c68c82        404MB
starter-cache-1     redis                            8.8-alpine          4b830f6ad718        164MB
starter-db-1        mcr.microsoft.com/mssql/server   2025-latest         8b39805405ae        2.2GB
starter-proxy-1     caddy                            2.11-alpine         003a97808e78        91.7MB
starter-web-1       ghcr.io/burra17/starter-web      latest              cfee8ed2c4bd        90.4MB
```

api och web kommer nu från ghcr.io. db, cache och proxy är färdiga images från Microsoft och Docker Hub, som förut.

**Bevis:** `curl.exe -i http://10.97.0.254/health` gav `200 OK` med `Via: 1.1 Caddy`, och jag loggade in i webbläsaren med `andre2@salj.test`, som jag registrerade i måndags: `POST http://10.97.0.254/api/auth/login` gav `200 OK`, sedan `me` och `todos`.

**Varför finns användaren kvar?**

Användaren ligger i databasen, och SQL Server sparar sina filer i volymen `sqldata` (`/var/opt/mssql`), utanför containrarna. När api byttes ut mot en ny image rördes varken db-containern eller volymen. Containrar ska gå att slänga, data ligger i volymer. Användaren försvinner bara om volymen tas bort, till exempel med `docker compose down -v`.

**Nämn två skäl till att servern inte ska bygga själv.**

1. **Det som testades är det som körs.** CI bygger, testar och publicerar en image med SHA-tagg. Bygger servern själv blir det ett nytt bygge, kanske med andra paketversioner, som aldrig har testats.
2. **Servern blir mindre och säkrare.** Den behöver ingen SDK, inget npm och inte minnet och tiden ett bygge tar. Ett bygge hämtar och kör kod från internet (NuGet, `npm ci`), och det ska inte ske på produktionsservern.

Dessutom blir rollback enkelt: en äldre SHA-tagg finns redan i registret (Övning 10).

## Övning 8: Servern driftsätter själv (spår B)

Spår B hämtar: servern frågar själv GHCR var femte minut. Ingen utifrån ansluter till servern, och GitHub har ingen nyckel till den.

- `/usr/local/bin/starter-deploy` ägs av root (`-rwxr-xr-x 1 root root`), så deploy kan köra scriptet men inte skriva om det.
- `/etc/systemd/system/starter-deploy.service` kör scriptet som deploy.
- `/etc/systemd/system/starter-deploy.timer` kör servicen 2 minuter efter start och sedan var femte minut.

**Första körningen för hand**, som deploy. Den hämtade `latest` som byggdes efter PR #41:

```text
ubuntu@starter-server:~$ sudo -iu deploy /usr/local/bin/starter-deploy
 ✔ Image ghcr.io/burra17/starter-web:latest Pulled    2.6s
 ✔ Image ghcr.io/burra17/starter-api:latest Pulled    6.9s
 ✔ Container starter-db-1    Healthy
 ✔ Container starter-api-1   Started
 ✔ Container starter-web-1   Started
2026-12-16T10:58:59+01:00 ny version driftsatt (tagg: enligt .env, annars latest)
```

**Med en ogiltig tagg:**

```text
ubuntu@starter-server:~$ sudo -iu deploy /usr/local/bin/starter-deploy "latest; whoami"
Ogiltig tagg, avbryter.
```

**Vad händer, och varför är det viktigt?**

Scriptet avvisar taggen direkt och gör ingenting mer, eftersom den inte är exakt 40 tecken av `0-9` och `a-f`. Det är viktigt för att taggen är text utifrån: i spår A kommer den från GitHub över SSH (`SSH_ORIGINAL_COMMAND`). Utan kontrollen skulle den som kommer åt nyckeln, eller lyckas ändra workflowen, kunna skicka in `; cat .env` eller `; rm -rf /opt/starter`. Det är samma princip som mot SQL-injektion i vecka 3: lita aldrig på indata, och släpp bara igenom det som uttryckligen är tillåtet (allowlist) i stället för att försöka stoppa det farliga. I spår B skickar timern ingen tagg, men jag kör scriptet med tagg för hand vid rollback, så kontrollen skyddar även mot mina egna stavfel.

**Timern:**

```text
ubuntu@starter-server:~$ systemctl list-timers starter-deploy.timer
NEXT                            LEFT    LAST                        PASSED UNIT                 ACTIVATES
Wed 2026-12-16 11:05:29 CET     4min 53s Wed 2026-12-16 11:00:29 CET 6s ago starter-deploy.timer starter-deploy.service
```

Utan något nytt i registret gör scriptet ingenting:

```text
Dec 16 11:00:44 starter-server starter-deploy[87688]: 2026-12-16T11:00:44+01:00 ingen ändring
```

**Bevis:** jag ändrade rubriken på inloggningssidan till "Logga in på Starter" ([#42](https://github.com/Burra17/Nemo-Test-Repo/pull/42)) och loggade inte in på servern.

| Vad | Klockslag |
|---|---|
| Merge, CI startar | 11:15:07 |
| `Publish images (api)` klar, allt finns på GHCR | 11:17:30 |
| Timern hämtar den nya versionen | 11:21:24 |
| Rubriken syns på `http://10.97.0.254/` | 11:21 |

```text
Dec 16 11:21:24 starter-server starter-deploy[89377]: 2026-12-16T11:21:24+01:00 ny version driftsatt (tagg: enligt .env, annars latest)
```

Från merge till synlig ändring tog det **ungefär 6 minuter**: drygt 2 minuter för CI och publish, sedan väntan på nästa timerkörning. Timern körde 11:16, strax innan publish var klar, så ändringen kom med körningen 11:21. Det är priset för att hämta: upp till ett intervall (5 minuter) extra. I spår A hade GitHub knuffat ut versionen direkt efter publish.

## Övning 9: Hälsokontroll och loggar

GitHub når inte min VM i spår B, så hälsokontrollen körs från min dator: [`scripts/halsokontroll.ps1`](../scripts/halsokontroll.ps1) anropar `/health` genom proxyn med `curl --fail --retry`, samma väg som en användare tar.

```text
PS> powershell -File scripts/halsokontroll.ps1
{"status":"ok"}
2026-12-16T11:24:24 OK: http://10.97.0.254/health svarar 200
```

**Bevis att kontrollen fungerar:** jag stoppade api med flit (`docker compose -f compose.server.yaml stop api`). Proxyn lever men når inte api, och svarar 502:

```text
PS> curl.exe --fail -i http://10.97.0.254/health
HTTP/1.1 502 Bad Gateway
Server: Caddy
Content-Length: 0

curl: (22) The requested URL returned error: 502
```

`--fail` gör att curl räknar 502 som ett fel (exit 22). Utan `--fail` hade curl nöjt sig med att ett svar kom.

**Vad hände med api vid nästa driftsättning?** Timern körde av en slump samtidigt, och startade api igen:

```text
Dec 16 11:31:56 starter-server systemd[1]: Starting starter-deploy.service - Hämta och starta senaste versionen av Starter...
Dec 16 11:31:58 starter-server starter-deploy[91682]:  Container starter-api-1 Starting
Dec 16 11:31:58 starter-server starter-deploy[91682]:  Container starter-api-1 Started
Dec 16 11:31:58 starter-server starter-deploy[91619]: 2026-12-16T11:31:58+01:00 ingen ändring
```

`docker compose up -d` ser till att allt i `compose.server.yaml` kör. api skulle köra men var stoppad, så den startades, fast ingen ny image fanns. Timern fungerar alltså också som en enkel självläkning. Scriptet skrev ändå "ingen ändring", eftersom det bara jämför images och inte om containrar har startats om.

Hälsoskriptet, som jag startade direkt efter 502:an, svarade OK 11:32:04: det försökte igen var femte sekund och fick svar när api var uppe. Retry behövs efter en driftsättning, eftersom api behöver några sekunder på sig, men den kan också dölja ett kort avbrott.

### Hitta i loggarna

**Proxyns rad för mitt anrop till `/health`** (`docker compose -f compose.server.yaml logs proxy`). Caddy loggar inte lyckade anrop med min Caddyfile, men felen loggas. `ts` 1797417116 är 11:31:56, samma sekund som min 502:

```text
proxy-1  | {"level":"error","ts":1797417116.5283053,"logger":"http.log.error","msg":"dial tcp: lookup api on 127.0.0.11:53: server misbehaving","request":{"remote_ip":"10.97.0.1","method":"GET","host":"10.97.0.254","uri":"/health","headers":{"User-Agent":["curl/8.23.0"]}},"status":502}
```

Felet är inte "connection refused" utan att namnet `api` inte går att slå upp: Dockers inbyggda DNS (`127.0.0.11`) svarar bara för containrar som kör, och api var stoppad.

**När api senast startade** (`docker compose -f compose.server.yaml logs api`):

Appens egna rader (`Now listening on: http://[::]:8080`, `Application started`) saknar tidsstämpel. Med `docker compose -f compose.server.yaml logs -t api` får varje rad Dockers tid. Timerns journal visar ändå när api senast startade efter att jag stoppat den: `Dec 16 11:31:58 ... Container starter-api-1 Started`.

**SSH-inloggningar** (`sudo journalctl -u ssh.service`). Min VM nås inte från internet, så alla försök kommer från min egen dator (`10.97.0.1`), med min nyckel (`SHA256:KMMmODu5...`). På en server med publik adress (spår A) hade här funnits försök från hela världen:

```text
Dec 16 05:56:16 starter-server sshd[72675]: Accepted publickey for ubuntu from 10.97.0.1 port 65170 ssh2: ED25519 SHA256:KMMmODu5oATDV1AHiXBHnKHPg+Jw/X8Lq/3idTPd1pk
Dec 16 11:30:56 starter-server sshd[91369]: Accepted publickey for ubuntu from 10.97.0.1 port 51482 ssh2: ED25519 SHA256:KMMmODu5oATDV1AHiXBHnKHPg+Jw/X8Lq/3idTPd1pk
```

**Vilken logg tittar jag i?**

| Problem | Logg |
|---|---|
| "Sidan är vit" | Först proxyn: `docker compose -f compose.server.yaml logs proxy`. Ger den 502 visar `ps` om api eller web är nere, och `logs api` eller `logs web` varför, t.ex. ett exception vid start. Felet kan också ligga i webbläsaren: Console och Network (F12). |
| "Jag kommer inte in med SSH" | Serverns journal: `sudo journalctl -u ssh.service` (`Failed publickey`, `Invalid user`). Kommer jag inte in alls behövs en annan väg in (`multipass shell`, leverantörens konsol). På min dator visar `ssh -v` vilken nyckel som erbjuds och var det stannar. |
| "Den nya versionen kom aldrig ut" | Först GitHub Actions: blev `Publish images` grön? Sedan timerns journal, `journalctl -u starter-deploy.service`: "ny version driftsatt", "ingen ändring" eller ett fel (`git pull`, `denied` från GHCR). Sist `docker compose -f compose.server.yaml images`: vilken image kör faktiskt? |

## Övning 10: Rollback

1. Versionen som fungerade: `2a25518323d01000e707f695c5282ef4541df491` (merge av [#42](https://github.com/Burra17/Nemo-Test-Repo/pull/42), rubriken "Logga in på Starter").
2. Trasig version med flit: rubriken "TRASIG VERSION" ([#44](https://github.com/Burra17/Nemo-Test-Repo/pull/44)). Testerna var gröna, felet syntes först på sidan. Timern driftsatte den.
3. Rollback utan att laga felet först, som deploy och sedan som ubuntu:

```text
deploy@starter-server:/opt/starter$ echo "IMAGE_TAG=2a25518323d01000e707f695c5282ef4541df491" >> .env
ubuntu@starter-server:~$ sudo systemctl start starter-deploy.service
ubuntu@starter-server:~$ journalctl -u starter-deploy.service -n 12 --no-pager
Dec 16 12:02:08 starter-server starter-deploy[97088]:  Container starter-api-1 Started
Dec 16 12:02:08 starter-server starter-deploy[97088]:  Container starter-web-1 Started
Dec 16 12:02:08 starter-server starter-deploy[97024]: 2026-12-16T12:02:08+01:00 ny version driftsatt (tagg: enligt .env, annars latest)
```

Rollbacken tog **några sekunder**. Den gamla imagen fanns redan på servern, så inget behövde byggas eller hämtas. Den gamla rubriken var tillbaka, och api och web kör SHA:n från steg 1:

```text
deploy@starter-server:/opt/starter$ docker compose -f compose.server.yaml images
CONTAINER           REPOSITORY                       TAG                                        IMAGE ID
starter-api-1       ghcr.io/burra17/starter-api      2a25518323d01000e707f695c5282ef4541df491   c8a77bda0846
starter-web-1       ghcr.io/burra17/starter-web      2a25518323d01000e707f695c5282ef4541df491   95e801b844cb
```

Timern läser `IMAGE_TAG` vid varje körning, så den höll kvar den gamla versionen fast `latest` fortfarande var trasig.

4. Framåt igen: rubriken lagad i [#45](https://github.com/Burra17/Nemo-Test-Repo/pull/45). När publish var klar tog jag bort raden `IMAGE_TAG` ur `.env` (`sed -i '/^IMAGE_TAG=/d' .env`), och servern följer `latest` igen:

```text
deploy@starter-server:/opt/starter$ docker compose -f compose.server.yaml images
CONTAINER           REPOSITORY                       TAG                 IMAGE ID
starter-api-1       ghcr.io/burra17/starter-api      latest              472f01b34812
starter-web-1       ghcr.io/burra17/starter-web      latest              893d906bffea
```

**Finns användarna kvar efter rollbacken? Varför?**

Ja. Rollbacken byter bara images för api och web. Användarna ligger i databasen, i volymen `sqldata`, och varken db-containern eller volymen rördes: scriptet kör bara `pull api web`, och db hade ingen ny image. `andre2@salj.test` finns kvar. Containrar går att slänga, data ligger i volymer.

**Varför backar vi till en SHA och inte till latest? Vad backar INTE när du backar koden?**

`latest` är en etikett som flyttas: under hela rollbacken pekade den på den trasiga versionen. SHA-taggen pekar alltid på exakt den image som byggdes och testades från just den committen, och den går att spåra tillbaka till koden.

Det som inte backar:

- **Databasen.** Data och schema stannar. Har den nya versionen ändrat schemat måste den gamla koden klara det nya, därför görs ändringar i databasen i små steg som är bakåtkompatibla.
- **`.env` och hemligheter.** En inställning som en ny version krävde ligger kvar.
- **Det som redan har hänt utanför appen**, t.ex. skickade mejl eller anrop till andra system.
- **`latest` i registret**, som pekar på den trasiga versionen tills en lagning publiceras.

## Övning 11: Skanna min egen server

Från min dator, bara mot min egen VM. nmap 7.80 på Windows kunde inte skicka egna paket över Hyper-V-kortet (`dnet: Failed to open device eth6`), så jag skannade med vanliga TCP-anslutningar: `-sT --unprivileged`.

**Alla TCP-portar:**

```text
PS> nmap -Pn -sT --unprivileged -T5 --max-retries 0 --min-rate 3000 --max-rtt-timeout 100ms -p1-65535 10.97.0.254
Starting Nmap 7.80 at 2026-12-18 10:59
Host is up (0.00032s latency).
Not shown: 65533 filtered ports
PORT   STATE SERVICE
22/tcp open  ssh
80/tcp open  http
Nmap done: 1 IP address (1 host up) scanned in 675.62 seconds
```

Av 65 535 portar svarar bara 22 och 80, precis som det ska vara i spår B. Skanningen startade efter att fällan var stängd. Med vanliga inställningar beräknades den ta 45 minuter: ufw kastar paketen utan att svara, så nmap måste vänta ut varje stängd port.

**Vad svarar på de öppna portarna:**

```text
PS> nmap -Pn -sT --unprivileged -sV -p 22,80,443 10.97.0.254
PORT    STATE    SERVICE VERSION
22/tcp  open     ssh     OpenSSH 9.6p1 Ubuntu 3ubuntu13.20 (Ubuntu Linux; protocol 2.0)
80/tcp  open     http    nginx 1.30.6
443/tcp filtered https
```

Port 80 är Caddy, men Caddy skickar vidare `Server: nginx/1.30.6` från web-containern. Den som skannar ser alltså webbserver och version (åtgärdas i Övning 12). 443 svarar inte: i spår B har Caddy ingen domän och lyssnar bara på 80.

**1. Databasen, Redis, api och web, uttryckligen:**

```text
PS> nmap -Pn -sT --unprivileged -p 1433,6379,8080,8081 10.97.0.254
PORT     STATE    SERVICE
1433/tcp filtered ms-sql-s
6379/tcp filtered redis
8080/tcp filtered http-proxy
8081/tcp filtered blackice-icecap
```

**2. Fällan öppnad med flit.** Timern pausad (`systemctl stop starter-deploy.timer`, annars hade nästa `up -d` stängt fällan), och en fil bara på servern, `compose.trap.yaml`, med `ports: - "6379:6379"` på cache:

```text
deploy@starter-server:/opt/starter$ docker compose -f compose.server.yaml -f compose.trap.yaml up -d cache
PS> nmap -Pn -sT --unprivileged -p 6379 10.97.0.254
PORT     STATE SERVICE
6379/tcp open  redis
```

**3. Fällan stängd igen** (`up -d cache` med bara `compose.server.yaml`, `compose.trap.yaml` borttagen, timern startad):

```text
PS> nmap -Pn -sT --unprivileged -p 6379 10.97.0.254
PORT     STATE    SERVICE
6379/tcp filtered redis
```

**Skillnaden:** ufw-reglerna var desamma hela tiden. Det enda som ändrades var en rad `ports:` i compose. Med den lägger Docker in egna regler före ufw, och Redis, som saknar lösenord som standard, blev nåbar för alla som når servern. Utan den svarar ingen på porten utifrån (`filtered`: ufw kastar paketen). Samma fälla som med databasen i Övning 4, nu bevisad med nmap.

## Övning 12: HTTPS, headers och uppdateringar

**HTTP till HTTPS:** gäller inte spår B. Caddy har ingen domän och lyssnar bara på port 80, och HTTPS står tunneln för. I spår A skickar Caddy själv vidare `http://` till `https://` med `308 Permanent Redirect`.

**Headers före** ([#48](https://github.com/Burra17/Nemo-Test-Repo/pull/48)). React-sidan från nginx saknade säkerhetsheaders, och båda svaren avslöjade programvara och version:

```text
PS> curl.exe -sI http://10.97.0.254/
HTTP/1.1 200 OK
Content-Type: text/html
Server: nginx/1.30.6
Via: 1.1 Caddy

PS> curl.exe -sI http://10.97.0.254/health
HTTP/1.1 401 Unauthorized
Server: Kestrel
Via: 1.1 Caddy
Www-Authenticate: Bearer
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
```

`/health` gav 401 med `curl -I`: den skickar HEAD, och API:t har bara gjort `GET /health` anonym. HEAD hamnar i fallback-policyn, som kräver inloggning.

**Headers efter:**

Först gick det inte: `git pull` på servern gav `Could not resolve host: github.com`. VM:en nådde internet (`ping 1.1.1.1` svarade) men Hyper-V:s DNS svarade inte, och omstart av `systemd-resolved` hjälpte inte. Jag pekade tillfälligt om DNS med `sudo resolvectl dns eth0 1.1.1.1 9.9.9.9` (gäller tills VM:en startas om), körde `git pull`, sedan `caddy validate` och `caddy reload`. Lärdom: `validate` och `reload` gick igenom även innan, men på den gamla filen. Kontrollera alltid att ändringen faktiskt har kommit (`git log -1`) innan du tror att den gäller. Utan DNS kunde timern inte heller hämta något.

```text
PS> curl.exe -sI http://10.97.0.254/
HTTP/1.1 200 OK
Content-Type: text/html
X-Content-Type-Options: nosniff
X-Frame-Options: DENY

PS> curl.exe -s -D - -o NUL http://10.97.0.254/health
HTTP/1.1 200 OK
Content-Type: application/json; charset=utf-8
Cross-Origin-Resource-Policy: same-origin
Referrer-Policy: no-referrer
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
```

| Header | Före | Efter |
|---|---|---|
| `Server` på `/` | `nginx/1.30.6` | borta |
| `Server` på `/health` | `Kestrel` | borta |
| `Via` | `1.1 Caddy` | borta |
| `X-Content-Type-Options` på `/` | saknas | `nosniff` |
| `X-Frame-Options` på `/` | saknas | `DENY` |

Varför: en angripare ska inte få veta vilken programvara och version som svarar, och säkerhetsheaders ska gälla alla svar, inte bara API:ts.

**Kontroller från vecka 3–4 mot servern:**

```text
PS> curl.exe -s -o NUL -w "%{http_code}  utan token: /api/todos`n" http://10.97.0.254/api/todos
401  utan token: /api/todos
PS> curl.exe -s -o NUL -w "%{http_code}  fel token: /api/auth/me`n" -H "Authorization: Bearer fel.token.har" http://10.97.0.254/api/auth/me
401  fel token: /api/auth/me
PS> curl.exe -s -o NUL -w "%{http_code}  okand sida: /api/finns-inte`n" http://10.97.0.254/api/finns-inte
401  okand sida: /api/finns-inte
```

Samma svar som lokalt i vecka 3–4: skyddet följer med appen till servern. Även en sida som inte finns ger 401 och inte 404. Fallback-policyn kräver inloggning först, så en anonym besökare får inte veta vilka adresser som finns.

**Automatiska säkerhetsuppdateringar:**

```text
ubuntu@starter-server:~$ systemctl is-enabled unattended-upgrades && cat /etc/apt/apt.conf.d/20auto-upgrades
enabled
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
ubuntu@starter-server:~$ sudo unattended-upgrade --dry-run --debug 2>&1 | grep -E "Packages that will be upgraded|No packages found"
No packages found that can be upgraded unattended and no pending auto-removals
```

Påslaget: paketlistan uppdateras och säkerhetsuppdateringar installeras varje dag. Just nu finns inget att installera. Det gäller bara Ubuntus paket (OpenSSH, kärnan, Docker från Ubuntus källor). Images för databasen, Redis och Caddy uppdateras inte av det; de behöver en ny tagg i compose och en ny `pull`.

## Övning 13 (VG): Databasen genom en SSH-tunnel

Databasen publiceras bara på serverns loopback ([#49](https://github.com/Burra17/Nemo-Test-Repo/pull/49)):

```yaml
  db:
    ports:
      - "127.0.0.1:1433:1433"
```

`127.0.0.1:` först är hela poängen. Utan det blir det fällan från Övning 4 och 11: porten öppen mot alla, förbi ufw.

**Servern lyssnar bara lokalt:**

```text
ubuntu@starter-server:~$ sudo ss -tlnp | grep 1433
LISTEN 0      4096       127.0.0.1:1433      0.0.0.0:*    users:(("docker-proxy",pid=210813,fd=8))

PS> nmap -Pn -sT --unprivileged -p 1433 10.97.0.254
PORT     STATE    SERVICE
1433/tcp filtered ms-sql-s
```

På servern lyssnar porten bara på `127.0.0.1`, och utifrån svarar den inte.

**Tunneln från min dator** (eget PowerShell-fönster, står öppet tills Ctrl+C):

```powershell
ssh -N -L 14333:127.0.0.1:1433 ubuntu@10.97.0.254
```

Port 14333 på min dator skickas genom SSH till `127.0.0.1:1433` på servern. Jag valde 14333 eftersom min dator har en egen SQL Server. I SSMS: Server name `127.0.0.1,14333`, SQL Server Authentication med `sa` (lösenordet från `.env` på servern, inte sparat i SSMS), Trust Server Certificate.

Resultat: SSMS visar databasen `Starter` med tabellerna `AspNetUsers`, `AspNetRoles`, `RefreshTokens`, `Teams` och `Todos`. `SELECT TOP (1000) ... FROM AspNetUsers` gav 2 rader: `andre2@salj.test` och `andre@salj.test`, med `PasswordHash` som Identity-hashar, inte lösenord i klartext. Statusraden visar `127.0.0.1,14333 (17.0 RTM) | sa | Starter`.

Felsökning på vägen: SSMS gav först fel 1225 ("anslutningen nekades"). Tunneln var igång och `sqlcmd -S 127.0.0.1,14333` med ett medvetet fel lösenord gav `Login failed for user 'sa'`, alltså nådde vi SQL Server i VM:en. Felet var att SSMS använde den markerade gamla anslutningen `localhost,1433` i historiken.

**Varför tunnel och inte öppen port?**

En öppen 1433 kan hela internet försöka logga in på. `sa` är ett känt användarnamn, så bara lösenordet skyddar, och robotar gissar dygnet runt. Med tunneln måste man först förbi SSH, där bara min nyckel släpps in (lösenordsinloggning är avstängd). Databasen syns inte ens utifrån, och allt i tunneln är krypterat. När jag stänger tunneln med Ctrl+C finns ingen väg in alls.

**Vad händer om någon glömmer `127.0.0.1:` och skriver `"1433:1433"`?** Docker publicerar då porten på alla nätverkskort och lägger egna regler förbi ufw, precis som Redis-fällan i Övning 11. Databasen blir nåbar från hela nätet. Därför skannar jag med nmap efter varje ändring av `ports:`.

