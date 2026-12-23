# DentaCare

Web aplikacija stomatološke ordinacije: online zakazivanje termina, nalazi, računi, plaćanje i loyalty program. Projektni zadatak iz predmeta Razvoj softvera I (FIT, Univerzitet „Džemal Bijedić” u Mostaru, 2026/27), urađen na početnom projektu predmeta.

| Folder                                 | Sadržaj                                                                                                                         |
| -------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| [`Market.Backend/`](Market.Backend/)   | ASP.NET Core Web API, .NET 10, Clean Architecture, CQRS (MediatR), FluentValidation, EF Core (SQL Server), JWT + refresh tokeni |
| [`Market.Frontend/`](Market.Frontend/) | Angular 21 (NgModules), Angular Material, ngx-translate (bosanski/engleski)                                                     |
| [`dokumenti/`](dokumenti/)             | ER dijagram i screenshotovi                                                                                                     |
| [`db-backups/`](db-backups/)           | backup baze (zip)                                                                                                               |

## Šta aplikacija radi

| Ko          | Mogućnosti                                                                                                                                 |
| ----------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| Posjetilac  | pregled usluga, stomatologa, ocjena i slobodnih termina; konvertor valuta                                                                  |
| Pacijent    | zakazivanje, otkazivanje i pomjeranje termina, nalazi, računi, plaćanje u KM ili EUR, loyalty bodovi, ocjenjivanje stomatologa, dashboard   |
| Stomatolog  | raspored po danima, otkazivanje termina, završetak posjete (usluge, nalaz, terapija), pregled vlastitih ocjena                             |
| Admin       | šifarnici, usluge, stomatolozi, radno vrijeme, loyalty nivoi, računi i povrat novca, kursna lista, dashboard s grafikonima                 |

Glavni flow: registracija pacijenta → izbor usluge i stomatologa → slobodan termin → zakazivanje → podsjetnik na dashboardu → otkazivanje ili pomjeranje (po potrebi) → završetak posjete i nalaz → račun s loyalty popustom → plaćanje → dodjela bodova → ocjena stomatologa → povrat novca (admin, po potrebi).

## Preduslovi

- .NET 10 SDK (10.0.100 ili noviji; verzija je zadana u `Market.Backend/global.json`)
- Visual Studio 2026 (v18) ili noviji, Rider 2025.3+ ili VS Code sa C# Dev Kit. Visual Studio 2022 ne može buildati .NET 10.
- Node.js `^20.19`, `^22.12` ili `>= 24` (zahtjev Angulara 21; preporuka: 22 ili 24 LTS)
- SQL Server na `localhost,1433`, korisnik `sa`, lozinka `test` (connection string je u `Market.Backend/Market.API/appsettings.json`)
- Repozitorij klonirajte u kratak folder (npr. `C:\rs1`) i jednom uključite duge putanje: `git config --global core.longpaths true`

## Pokretanje backenda

Jednom na računaru (HTTPS certifikat za localhost):

```bash
dotnet dev-certs https --trust
```

Pokretanje iz foldera `Market.Backend`:

```bash
dotnet run --project Market.API --launch-profile https
```

U Visual Studiju: startup projekat `Market.API`, profil `https` (prvi u listi).

- API: `https://localhost:7100` (i `http://localhost:5100`, koji preusmjerava na https)
- Swagger: `https://localhost:7100/swagger`
- Baza `Market2026` se pri pokretanju sama kreira i migrira, a demo podaci se upisuju u okruženjima `Development` i `Testing`.
- Profil `https-testing` pokreće okruženje `Testing` (vidi „Okruženja”).

## Pokretanje frontenda

Iz foldera `Market.Frontend`:

```bash
npm ci
npm start
```

Aplikacija: `http://localhost:4200`. Backend mora biti pokrenut.

Ako HTTPS certifikat ne radi, pokrenite backend s profilom `http` i u `src/environments/environment.development.ts` stavite `apiUrl: 'http://localhost:5100'`.

## Korisnici (demo podaci)

| Email                     | Lozinka       | Uloga               |
| ------------------------- | ------------- | ------------------- |
| `admin@dentacare.local`   | `Admin123!`   | Admin (`/admin`)    |
| `dentist@dentacare.local` | `Dentist123!` | Dentist             |
| `patient@dentacare.local` | `Patient123!` | Patient             |
| `string`                  | `string`      | Patient, za Swagger |
| `test`                    | `test123`     | Patient, za testove |

Poslije prijave (kad nema `returnUrl`): admin ide na `/admin/dashboard`, pacijent na `/client/dashboard`, stomatolog na `/client/schedule`. Novi pacijent se može registrovati na `/auth/register` (odmah je prijavljen i uvijek dobija ulogu Patient). Lozinka mora imati najmanje 8 znakova, bar jedno slovo i jednu cifru.

## Plaćanje karticom (Stripe, test mode)

Aplikacija radi i bez Stripe ključa; tada ne radi samo dugme „Plati karticom”. Tajni ključ se ne nalazi u repozitoriju. Postavka se zove `Stripe:SecretKey` i svako je upisuje na svom računaru, iz foldera `Market.Backend`:

```bash
dotnet user-secrets set "Stripe:SecretKey" "<tvoj test ključ>" --project Market.API
```

- Test ključ (počinje sa `sk_test_`) nalazi se na Stripe Dashboardu, u dijelu za API ključeve. Koristi se samo test ključ, nikad pravi.
- Umjesto user-secrets može i varijabla okruženja `Stripe__SecretKey`. U okruženju `Testing` je to jedini način, jer se user-secrets učitavaju samo u `Development`.
- Poslije upisa ključa ponovo pokrenuti backend.
- Test kartica: `4242 4242 4242 4242`, bilo koji budući datum i bilo koji CVC. Pravi novac se ne naplaćuje.

## Okruženja (environments)

|                                         | Development                 | Testing                           | Production                  |
| --------------------------------------- | --------------------------- | --------------------------------- | --------------------------- |
| Namjena                                 | svakodnevni razvoj          | lokalno, ponaša se kao produkcija | server                      |
| Backend profil                          | `https` / `http`            | `https-testing`                   | –                           |
| Frontend                                | `npm start`                 | `npm run start:testing`           | `npm run build`             |
| Baza                                    | `Market2026`                | `Market2026_Testing`              | iz konfiguracije servera    |
| Demo podaci                             | da                          | da                                | ne                          |
| Swagger                                 | da                          | ne                                | ne                          |
| Detalji greške (stack trace) u odgovoru | da                          | ne                                | ne                          |
| JWT ključ                               | `DEV_ONLY_…`                | `TESTING_ONLY_…`                  | tajni ključ u `Jwt__Key`    |
| CORS                                    | `http://localhost:4200`     | `http://localhost:4200`           | iz konfiguracije servera    |
| Email                                   | ispis u log (`[DEV EMAIL]`) | ispis u log                       | SMTP (`Email__Smtp__Host`…) |
| `Frontend:BaseUrl` (link u emailu)      | `http://localhost:4200`     | `http://localhost:4200`           | `Frontend__BaseUrl`         |

**Backend** – `appsettings.json` važi za sva okruženja, a `appsettings.Development.json` / `appsettings.Testing.json` ga dopunjavaju. Connection string za Development je namjerno u `appsettings.json`, da `dotnet ef` i Package Manager Console rade bez podešavanja okruženja.

Produkcija se lokalno ne pokreće: bez pravog ključa (varijabla okruženja `Jwt__Key`, najmanje 32 znaka), dozvoljenih domena (`Cors__AllowedOrigins__0`), SMTP servera (`Email__Smtp__Host`), adrese frontenda (`Frontend__BaseUrl`) i povratnih adresa za Stripe (`Stripe__SuccessUrl`, `Stripe__CancelUrl`) API se ne starta. Ključevi `DEV_ONLY_…` i `TESTING_ONLY_…` su javni (u repozitoriju su) i dozvoljeni su samo u svom okruženju. Automatski testovi koriste posebno okruženje `IntegrationTests` (in-memory baza).

**Frontend** – uvijek importujte `environments/environment`:

| Fajl                                          | Kada se koristi                                                                          |
| --------------------------------------------- | ---------------------------------------------------------------------------------------- |
| `src/environments/environment.development.ts` | `npm start` / `ng serve` (API `https://localhost:7100`)                                  |
| `src/environments/environment.testing.ts`     | `npm run start:testing` (optimizovan build kao produkcija, API `https://localhost:7100`) |
| `src/environments/environment.ts`             | `npm run build` (produkcija; `apiUrl` postavite prije objave)                            |

Access token se šalje samo na `environment.apiUrl`, nikad na druge domene.

## Migracije

Iz foldera `Market.Backend` (prvi put `dotnet tool restore` instalira odgovarajuću verziju `dotnet-ef` iz `dotnet-tools.json`):

```bash
dotnet tool restore
dotnet ef migrations add NazivMigracije -p Market.Infrastructure -s Market.API -o Migrations
```

Package Manager Console (Default project: `Market.Infrastructure`, startup projekat `Market.API`):

```powershell
Add-Migration NazivMigracije
```

Baza se ažurira sama pri pokretanju API-ja (ili `Update-Database`).

## Testovi

Iz foldera `Market.Backend`:

```bash
dotnet test
```

Integracijski testovi koriste in-memory bazu (okruženje `IntegrationTests`).

Frontend testovi, iz foldera `Market.Frontend`:

```bash
npm test
```

## Dodatne napomene

- **Valute:** bazna valuta je KM (BAM). Kursna lista ima historiju: svaki kurs važi od `validFromUtc`. EUR je fiksno 1,95583. Uz svaki račun, plaćanje i povrat čuvaju se valuta, iznos i primijenjeni kurs.
- **Kursevi ECB-a:** automatsko preuzimanje (Frankfurter) je isključeno. Uključuje se sa `"ExchangeRates": { "Provider": "Frankfurter" }` u `appsettings.json` ili varijablom `ExchangeRates__Provider=Frankfurter`; ECB ne objavljuje RSD, pa se taj kurs unosi ručno.
- **Zaboravljena lozinka:** link je jednokratan i važi 30 minuta. U okruženjima Development i Testing email se ne šalje, nego se ispisuje u konzolu backenda i u `Logs/app-*.log` (red počinje sa `[DEV EMAIL]`), pa se link kopira odatle.
