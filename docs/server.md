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

