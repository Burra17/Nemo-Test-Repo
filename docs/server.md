# En egen server (vecka 6)

Spår B: lokal server i Multipass (`starter-server`, Ubuntu 24.04, 2 CPU, 4 GB minne, 20 GB disk).
VM:ens adress var `10.97.0.88` (från `multipass info starter-server`) och blev `10.97.0.254` efter en omstart av datorn. Den nås bara från min egen dator. SSH frågade om den nya adressen, men fingeravtrycket var detsamma som i Övning 1 (`SHA256:X2d35yp...`), så det var samma server.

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

