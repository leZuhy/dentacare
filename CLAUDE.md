# DentaCare

Web aplikacija stomatološke ordinacije. Projektni zadatak iz predmeta Razvoj softvera I (FIT, Univerzitet "Džemal Bijedić" u Mostaru, 2026/27). Radi se samostalno, na početnom projektu predmeta.

## Tehnologije

- Backend (`Market.Backend`): ASP.NET Core Web API, .NET 10, Clean Architecture (Domain, Application, Infrastructure, API), CQRS (MediatR), FluentValidation, EF Core, SQL Server.
- Frontend (`Market.Frontend`): Angular 21, Angular Material, ngx-translate (bosanski i engleski).
- Baza: `localhost,1433`, korisnik `sa`, lozinka `test` (samo za lokalni razvoj).
- Pokretanje: backend `dotnet run --project Market.API --launch-profile https` (iz `Market.Backend`), frontend `npm start` (iz `Market.Frontend`). Detalji su u `README.md`.
- Backend pri pokretanju sam primijeni nove migracije (`MigrateAsync` u `DatabaseInitializer`).

## Uloge i glavni flow

Uloge: Admin, Dentist, Patient (enum `Role` na `MarketUser`).

Glavni flow: registracija pacijenta, izbor usluge i stomatologa, prikaz slobodnih termina, zakazivanje, podsjetnik (upit za termine u narednih 24 h), otkazivanje ili pomjeranje najkasnije 24 h prije početka, završetak posjete (izvedene usluge i nalaz), račun, plaćanje u KM ili EUR, loyalty bodovi, ocjena stomatologa, povrat novca pri otkazivanju plaćenog termina.

## Poslovna pravila

- Loyalty bodovi: 1 bod po plaćenoj KM. Nivoi: Bronze, Silver, Gold. Popust ne smije preći iznos računa.
- Plaćanje je simulirano (bez pravog novca). Uz svako plaćanje i povrat čuvaju se valuta, iznos, primijenjeni kurs i RateValidFromUtc. Preračun ide kroz `ICurrencyConverter` iz startera (bazna valuta KM) i radi se kad pacijent izabere valutu na računu (#23), ne pri plaćanju.
- Cijena usluge se kopira u `AppointmentService` (`PriceAtTimeBam`), da kasnija promjena cjenovnika ne mijenja stare račune.
- Ocjena stomatologa: jedna po terminu, samo za završen termin. Ocjena se može izmijeniti, ali se ne briše.
- Svi entiteti nasljeđuju `BaseEntity` (`Id`, `IsDeleted` za soft delete, `CreatedAtUtc`, `ModifiedAtUtc`). `DentalService.IsActive` znači "trenutno se ne nudi", a `IsDeleted` znači obrisano.
- Šifarnik koji koristi drugi entitet (npr. Specialization kod Dentist, ServiceCategory kod DentalService) ne smije se obrisati dok je u upotrebi (409). Neaktivna usluga se računa kao upotreba.
- Podsjetnici su samo unutar aplikacije (upit, bez pozadinskog servisa i bez emaila).
- Radno vrijeme (WorkingHours) unosi samo admin. Početak mora biti prije kraja. Intervali istog stomatologa u istom danu se ne preklapaju, a dodirivanje (08–12 i 12–16) je dozvoljeno. Brisanje stomatologa briše i njegova radna vremena.
- Usluga (DentalService) se ne briše, nego isključuje (`IsActive = false`). Nema Delete endpointa, jer bi obrisana usluga nestala iz starih termina i računa. Naziv usluge je jedinstven u cijeloj ordinaciji. Cijena je veća od 0 KM, najviše 2 decimale, do 10 000 KM. Trajanje je od 15 do 480 minuta, u koracima od 15 (zbog slobodnih termina).
- Loyalty nivoi (LoyaltyTier): naziv i prag bodova (MinPoints) su jedinstveni. Viši nivo mora imati strogo veći popust (0–40 %, najviše 2 decimale). Početni nivo (0 bodova) se ne briše (409) i prag mu ostaje 0; prepoznaje se po bodovima, ne po nazivu. Nivo koji koristi neki loyalty račun se ne briše (409). Seed: Bronze 0/0 %, Silver 500/5 %, Gold 1500/10 % (StaticDataSeeder).
- Registracija pravi MarketUser (uloga Patient), Patient i LoyaltyAccount na početnom nivou (0/0 bodova) jednim `SaveChangesAsync`, tj. u jednoj transakciji baze. Telefon i datum rođenja su opcionalni i unose se u profilu pacijenta (#9). Bodovi se ne troše, određuju samo nivo: LifetimePoints samo raste i po njemu se određuje nivo; popust je procenat nivoa u trenutku završetka posjete. Bodovi se dodjeljuju pri plaćanju (#24, vidi pravilo o dodjeli bodova). Pacijent bez profila (stariji nalozi, demo seed) dobija ga u `SeedPatientProfilesAsync`.
- Slobodni termini se računaju iz radnog vremena, koje je u lokalnom vremenu ordinacije (zona iz `Clinic:TimeZoneId` u `appsettings.json`), pa se pretvaraju u UTC. Koraci su 15 minuta od početka intervala, a termin mora cijeli stati u interval. Termin zauzima svaki termin koji nije otkazan (`Status != Cancelled`); dodirivanje je dozvoljeno. Termini u prošlosti se ne nude.
- Slobodne termine vidi i neprijavljen posjetilac (`GET api/public/free-slots`), a za zakazivanje mora biti prijavljen (#13). Raspon je najviše 14 dana (oba datuma uključena, `FreeSlotCalculator.MaxRangeDays`). Lista nema paging, jer nije CRUD lista nego izračun nad ograničenim rasponom.
- Zakazivanje (`POST api/appointments`) smije samo pacijent; pacijent se uzima iz tokena (u body-ju nema `PatientId`). Pacijent bira jednu uslugu, `EndUtc` = početak + trajanje usluge, a puna cijena se kopira u `PriceAtTimeBam` (loyalty popust ide tek na račun).
- `StartUtc` mora biti u UTC (završava sa "Z"), inače 400. Početak mora biti tačno jedan od slobodnih slotova, provjeren ponovo kroz `FreeSlotCalculator` (radno vrijeme, korak 15 min, ne u prošlosti, ne preko zauzetih), inače 409.
- Pacijent ne smije imati dva termina koja se preklapaju, ni kod različitih stomatologa (409). Dodirivanje je dozvoljeno.
- Termin se može zakazati najviše `Clinic:MaxBookingDaysAhead` (60) dana unaprijed, po lokalnom datumu ordinacije (409). Free-slots poštuje istu granicu: iza nje vraća praznu listu.
- Zaštita od istovremenog zakazivanja: `Dentist.ScheduleVersion` je concurrency token. Svako zakazivanje mijenja `ScheduleVersion` u istom `SaveChangesAsync` kao i termin. Ako je neko drugi u međuvremenu zakazao kod istog stomatologa, EF baci `DbUpdateConcurrencyException`, ništa se ne snimi, a handler vraća 409. Unique indeks `(DentistId, StartUtc)` ostaje kao dodatna zaštita. Svaka buduća izmjena termina koja zauzima vrijeme (npr. pomjeranje u #15) mora takođe promijeniti `ScheduleVersion`.
- Otkazivanje (`POST api/appointments/{id}/cancel`, bez body-ja, 204) smiju pacijent i stomatolog (svako samo svoj termin; tuđi → 404), najkasnije `Clinic:CancellationMinHoursBefore` (24) sati prije početka, i samo termin u statusu Scheduled; inače 409. Pamte se `CancelledAtUtc` i `CancelledByUserId`, a detalji termina vraćaju `CancelledByRole`. Frontend (`environment.clinic.cancellationMinHoursBefore`) samo onemogući dugme; pravilo provjerava server.
- Pomjeranje termina (#58): samo pacijent, za vlastiti zakazan termin, najkasnije `Clinic:CancellationMinHoursBefore` sati prije starog početka (`AppointmentCancellationPolicy`). Mijenja se samo vrijeme: isti stomatolog, ista usluga, isti Id, a trajanje ostaje `EndUtc - StartUtc`. Novo vrijeme prolazi ista pravila kao zakazivanje (slobodan slot, pacijent nije zauzet, najviše `MaxBookingDaysAhead` dana unaprijed) i mijenja `Dentist.ScheduleVersion`. Termin koji se pomjera ne zauzima sam sebe (`excludeAppointmentId`). Pravila za zauzimanje vremena su na jednom mjestu, u `AppointmentSlotChecker`.
- Raspored stomatologa (#16, `GET api/appointments/schedule?date=`): stomatolog vidi samo svoj raspored za jedan lokalni dan: radno vrijeme za taj dan u sedmici i termine koji počinju tog dana, uključujući otkazane. Lokalni dan se u UTC pretvara kroz `ClinicDay.ToUtcRange` (dan promjene sata ima 23 ili 25 h). Lista nema paging, jer je ograničena na jedan dan.
- Završetak posjete (#17, `POST api/appointments/{id}/complete`, 204): samo stomatolog kojem termin pripada (tuđi → 404), samo termin u statusu Scheduled i tek kad je počeo (`StartUtc <= sada` iz `TimeProvider`); inače 409. Body: `findings` (obavezno, do 2000), `therapy` (opcionalno, do 2000), `additionalDentalServiceIds` (0–20 Id-eva, ista usluga može više puta). Granice su u `MedicalRecordEntity.Constraints` i `medical-record-constraints.ts`. Zakazana usluga ostaje i ne može se ukloniti; svaki dodatni Id je novi red u `AppointmentService` s kopiranom trenutnom cijenom. Samo aktivne usluge; neaktivna ili nepostojeća → 409. Status = Completed, `CompletedAtUtc` i `MedicalRecord` (1 : 0..1, jedinstveni indeks na `AppointmentId`) snimaju se jednim `SaveChangesAsync`. Završetak ne mijenja `ScheduleVersion`, jer ne zauzima novo vrijeme.
- Račun (#20): nastaje automatski pri završetku posjete, u istom `SaveChangesAsync` kao `Status = Completed` i `MedicalRecord`, pa završen termin nikad nije bez računa. Nema endpointa za pravljenje računa. `Invoice` je 1 : 0..1 s terminom (jedinstveni indeks na `AppointmentId` s filterom). Stavke računa su postojeći redovi `AppointmentService` (nema posebne tabele). `SubtotalBam` = zbir `PriceAtTimeBam` svih redova termina (zakazana i dodatne usluge, zato handler učitava `Services` sa `Include`), `DiscountBam` = `SubtotalBam * DiscountPercent / 100`, zaokruženo (#21), `TotalBam` = `SubtotalBam - DiscountBam`, nikad ispod 0. Računanje i zaokruživanje (2 decimale, `MidpointRounding.AwayFromZero`) je u `InvoiceCalculator`. Iznosi su `decimal(10,2)`. Status: `Unpaid = 1`, `Paid = 2` (postavlja #22). `IssuedAtUtc` iz `TimeProvider`.
- Loyalty popust na računu (#21): procenat je `DiscountPercent` nivoa (`LoyaltyAccount.Tier`) na kojem je pacijent u trenutku završetka posjete; handler ga čita posebnim upitom (projekcija), a pacijent bez loyalty računa dobija 0 %. `InvoiceCalculator` prima procenat (0–100, inače `ArgumentOutOfRangeException`), a ne iznos. Na računu se čuva snapshot `DiscountPercent` (`decimal(5,2)`) i `LoyaltyTierName` (`nvarchar(50)`, `null` za račune prije #21), da kasnija promjena nivoa ne mijenja stari račun; GET računa čita snapshot s računa, nikad današnji nivo pacijenta. Frontend: red popusta "Loyalty popust (Silver, 5 %)" se ne prikazuje kad je popust 0.
- Čitanje računa (`GET api/appointments/{id}/invoice`, policy `AnyRole`): pacijent i stomatolog samo za svoj termin, admin sve; tuđi, nepostojeći ili termin bez računa → 404. Završeni termini od prije #20 nemaju račun i to se ne popravlja.
- Plaćanje računa (#22, `POST api/appointments/{id}/invoice/payment`, body `{ currencyCode }`, 201 `{ id }`): samo pacijent, za račun svog termina (IDOR u `Where` preko `Appointment.Patient.UserId`; tuđi, nepostojeći ili termin bez računa → 404). Od #23 plaćanje ne preračunava: `Payment` kopira s računa `CurrencyCode`, `AmountInCurrency` (→ `Amount`), `TotalBam` (→ `AmountBam`), `RateToBam` i `RateValidFromUtc`. `currencyCode` u body-ju je potvrda onoga što je pacijent vidio: ako se ne poklapa s `Invoice.CurrencyCode` (bez obzira na velika i mala slova) → 409 "Valuta je promijenjena, osvježite račun." Ta provjera ide poslije provjere statusa. Valuta mora biti u `Clinic:PaymentCurrencies` (`["BAM","EUR"]`, ista lista u `environment.clinic.paymentCurrencies`), inače 400. Plaća se samo `Unpaid` račun, inače 409. `Payment` (`Type = Payment`, `Provider = Simulated`) i `Invoice.Status = Paid` snimaju se jednim `SaveChangesAsync`. Jedinstveni indeks na `Payments(InvoiceId)` s filterom `[Type] = 1 AND [IsDeleted] = 0` štiti od istovremenog duplog plaćanja (`DbUpdateException` → 409).
- Valuta računa (#23): račun čuva `CurrencyCode` (`nchar(3)`), `AmountInCurrency` (`decimal(10,2)`), `RateToBam` (`decimal(18,6)`, isto značenje kao u `Payment`), `RateValidFromUtc` (`null` za BAM) i `CurrencyChangedAtUtc` (`null` dok pacijent ne promijeni valutu). `SubtotalBam`, `DiscountBam` i `TotalBam` su uvijek u KM. Novi račun (završetak posjete): `InvoiceEntity.BaseCurrencyCode` ("BAM"), `AmountInCurrency = TotalBam`, `RateToBam = 1`, bez konvertera. Računi od prije #23 dobili su iste vrijednosti u migraciji `AddInvoiceCurrency` (ručni `UPDATE` u `Up`). Promjena valute: `PUT api/appointments/{id}/invoice/currency`, body `{ currencyCode }`, 204, samo pacijent (IDOR u `Where`; tuđi, nepostojeći ili termin bez računa → 404), samo `Unpaid` (409), valuta iz `Clinic:PaymentCurrencies` (validator, 400; pravilo je kopija validatora plaćanja i mijenja se na oba mjesta). Server uvijek preračuna od `TotalBam` kroz `ICurrencyConverter` po kursu koji važi sada (`TimeProvider`) i zaključa iznos i kurs na računu; i ista valuta kao trenutna se ponovo obračuna. GET računa vraća i `CurrencyCode`, `AmountInCurrency`, `RateToBam`, `RateValidFromUtc`. Svjesno ostavljeno: PUT valute i plaćanje u istoj milisekundi (dva taba) nemaju zaštitu u bazi; frontend onemogućava dugmad dok PUT traje.
- `Payment` je snapshot plaćanja: `CurrencyCode` (tekst, ne FK), `Amount` (u valuti), `AmountBam`, `RateToBam` (= `ToRateToBase` iz konvertera: koliko KM vrijedi 1 jedinica valute, EUR 1,95583, BAM 1; `decimal(18,6)`), `RateValidFromUtc` (`null` za BAM), `PaidAtUtc` iz `TimeProvider` i `PointsAwarded` (bodovi dodijeljeni za ovo plaćanje, 0 za plaćanja prije #24). Povrat (#26) je red u istoj tabeli s `Type = Refund`, bez posebne tabele. `Provider` (Simulated/Stripe) i `ProviderReference` su za Stripe issue. GET računa vraća `payment` (samo red `Type = Payment`, s `PointsAwarded`) ili `null`.
- Dodjela bodova (#24): pri plaćanju pacijent dobija `Math.Floor(Payment.AmountBam)` bodova (1 bod po plaćenoj KM, poslije popusta, uvijek iz KM iznosa, i kad je plaćeno u EUR). Bodovi se dodaju na `PointsBalance` i `LifetimePoints`, broj se upisuje u `Payment.PointsAwarded` (za povrat u #26), a nivo postaje najviši `LoyaltyTier` čiji je `MinPoints <= LifetimePoints` (`LoyaltyTierResolver`, bez baze, unit testovi). Novi nivo važi tek za sljedeće račune (stari računi imaju snapshot popusta iz #21). Nema tabele s historijom bodova (izbačeno iz obima). Dodjelu radi `LoyaltyPointsService.AwardForPaymentAsync` (scoped, bez `SaveChangesAsync`): pozivalac (simulirano plaćanje, kasnije Stripe) snima bodove, nivo, `Payment` i `Invoice.Status = Paid` jednim `SaveChangesAsync`. Loyalty račun se nalazi preko pacijenta s računa (`Invoice.Appointment.PatientId`), nikad od klijenta; pacijent bez loyalty računa → 409 i ništa se ne snima. Neuspjelo plaćanje (404, 409) ne mijenja bodove. Svjesno ostavljeno: dva istovremena plaćanja različitih računa istog pacijenta mogu izgubiti bodove jednog plaćanja (nema concurrency tokena na `LoyaltyAccount`).

## Tehnička pravila (iz uputa predmeta)

- Kod i komentari su na engleskom (nazivi klasa, metoda, varijabli). Tekst koji korisnik vidi može biti na bosanskom.
- Entitet se nikad ne vraća kroz API, nego DTO.
- Svaka forma ima validaciju te provjeru autentifikacije i autorizacije na frontendu i backendu (FluentValidation na backendu).
- Paging i filteri na svim CRUD listama.
- `async`/`await` i `CancellationToken`. Dependency Injection na frontendu i backendu.
- Konfiguracija ide u `appsettings*.json` i `environment*.ts`, ništa hardkodirano.
- Tajne (lozinke, API ključevi) nikad ne idu u repozitorij, jer je javan. Koristiti user-secrets ili environment varijable.
- Najmanje 2 unit testa nad mojom logikom. Angular komponente, moduli i lazy loading.
- Imena claimova u tokenu su kratka, iz `AppClaimTypes` (`Market.Shared/Constants`). JwtBearer ima `MapInboundClaims = false` i `RoleClaimType = AppClaimTypes.Role`. Frontend čita ista imena.

## Konvencije koda

- Novi CRUD (šifarnik ili jednostavan entitet) radi se po uzoru na `Catalog/Specializations`, backend i frontend.
- Backend:
  - file-scoped namespace (`namespace X;`), bez nekorištenih `using` redova;
  - svaka akcija je folder u `Modules/<Grupa>/<Entitet>/Commands|Queries/<Akcija>/` s Command/Query, Dto, Handler i (za Create/Update) Validator;
  - imena u jednini kao `ListSpecializationQuery`, `ListSpecializationQueryDto`;
    - komanda koja ništa ne vraća je `IRequest` (handler `IRequestHandler<Command>`, `Task Handle`), ne `IRequest<Unit>` i `return Unit.Value` (starije Update/Delete komande se prebacuju u issueu "Sitnice");
  - svako pravilo validatora ima `.WithMessage(...)` na bosanskom; granice (npr. dužina) dolaze iz `Entity.Constraints`;
  - jedinstveni indeks uvijek s `HasFilter("[IsDeleted] = 0")`; validator za Update isključuje vlastiti red (`x.Id != command.Id`);
  - `AsNoTracking()` samo kod čitanja, nikad u Update i Delete handleru; brisanje je soft delete kroz `Remove`;
  - Id za Update dolazi iz rute (`[JsonIgnore]` na `Id` u komandi);
  - kod brisanja povezanih entiteta s `Restrict` prvo se brišu djeca, pa roditelj;
  - ruta kontrolera `api/<ime-u-mnozini>` malim slovima s crticom (npr. `api/service-categories`); `[Authorize(Policy = ...)]` na klasi kad sve akcije imaju istu ulogu;
  - referentni podaci idu u `StaticDataSeeder` (`HasData`, fiksni Id, `SeedDateUtc`), demo podaci u `DynamicDataSeeder`.
  - svaki kontroler ima `[Authorize(Policy = ...)]`, osim `PublicCatalogController` (`[AllowAnonymous]`, ruta `api/public`): javni podaci se vraćaju kroz posebne upite i DTO-e (samo aktivne usluge, stomatolozi s aktivnim nalogom, bez emaila), a admin endpointi ostaju admin-only; integracijski test `List_AsNonAdmin_Returns403` je obavezan za svaki novi admin kontroler.
  - zapisi koji moraju nastati zajedno (npr. korisnik, pacijent i loyalty račun) povezuju se navigacijama i snimaju jednim `SaveChangesAsync`, bez `BeginTransaction`, jer InMemory baza u testovima ne podržava transakcije.
  - soft delete je UPDATE, pa FK `Restrict` ne štiti od brisanja: provjera "u upotrebi" (409) uvijek ide u Delete handler.
  - komentari samo gdje su baš potrebni, kratko: šta kod radi, bez tehničkog objašnjenja, da ga razumije neko ko ga prvi put vidi;
  - DTO polja su `required` s `{ get; init; }`; enum u DTO-u ima `[JsonConverter(typeof(JsonStringEnumConverter))]`, jer nema globalnog pretvaranja enuma u tekst;
  - `Market...Exception` (404, 409...) je za greške korisnika ili stanja podataka; greška u našem kodu (npr. pogrešan argument metode) baca `ArgumentException` / `ArgumentOutOfRangeException` (→ 500);
  - policy `AnyRole` je za endpointe koje smiju sve uloge; vlasništvo (IDOR) se i dalje provjerava u handleru.
  - IDOR zaštita: svaki handler koji čita ili mijenja termin, račun, plaćanje, karton ili ocjenu
    provjerava da zapis pripada trenutnom korisniku (`IAppCurrentUser.UserId`):
  - pacijent: `x.Patient.UserId == userId` (za račun i ostalo preko `Appointment.Patient`);
  - stomatolog: `x.Dentist.UserId == userId`;
  - admin: sve.
    Provjera ide u sam upit (`Where`), ne poslije učitavanja. Tuđi zapis vraća 404, ne 403,
    da se ne otkrije da zapis postoji. Id pacijenta ili stomatologa nikad ne dolazi od klijenta
    (iz body-ja ili rute), nego se nalazi preko `UserId` iz tokena.
    Za svaki takav endpoint je obavezan integracijski test "tuđi zapis → 404".
- Termin (Appointment) čuva StartUtc i EndUtc u UTC; trajanje se ne čuva posebno (EndUtc - StartUtc).
  Statusi: Scheduled = 1, Cancelled = 2, Completed = 3. CancelledAtUtc je popunjen samo za otkazan termin.
- Pacijent pri zakazivanju bira jednu uslugu. Stomatolog pri završetku može dodati izvedene usluge.
  Svaki red u AppointmentService je jedan zahvat (ista usluga može biti više puta), cijena se kopira
  u PriceAtTimeBam, a račun je zbir tih cijena.
- Stomatolog sa bar jednim terminom u statusu Scheduled ne može se obrisati (409).
- trenutno vrijeme se uzima iz `TimeProvider` (DI), nikad `DateTime.UtcNow` u handlerima i servisima, da se može testirati;
- logika bez baze (npr. `FreeSlotCalculator`) ide u posebnu klasu koja prima sve podatke kao parametre, pa se testira unit testovima.
- Frontend:
  - fajlovi `ime.vrsta.ts` (`.service.ts`, `.model.ts`, `.component.ts`);
  - tipovi prate backend DTO-e i imena (`ListSpecializationQuery` → `ListSpecializationRequest`);
  - lista nasljeđuje `BaseListPagedComponent`, forma `BaseFormComponent` (ista komponenta za dodavanje i izmjenu, rute `/new` i `/:id/edit`);
  - greške sa servera kroz `applyServerErrors`, potvrda brisanja kroz `DialogHelperService.confirm`;
  - sav tekst za korisnika kroz prevode u `bs.json` i `en.json`;
  - admin meni: KATALOG (šifarnici), KLINIKA (stomatolozi, kasnije termini), SISTEM.
    - granice validacije (dužina, min, max, korak) postoje i u `Entity.Constraints` na backendu i u formi na frontendu, pa se mijenjaju na oba mjesta;
  - novi validator ide u `AppValidators` (`core/forms/validators.ts`), uz red u `validation-messages.ts` i ključ u `bs.json` i `en.json`;
    - tekst koji backend provjerava sa `NotEmpty()` dobija na frontendu `Validators.required` + `AppValidators.notBlank` (`required` sam prihvata "   ").
  - javne liste (npr. `/services`, `/dentists`) čuvaju filtere i stranicu u URL-u: `queryParamMap` je jedini izvor istine, promjena filtera ide kroz `router.navigate` (`queryParamsHandling: 'merge'`, stranica se vraća na 1, default vrijednost se briše iz URL-a), a `goToPage`/`changePageSize` mijenjaju URL umjesto direktnog učitavanja. Vrijednosti iz URL-a se provjeravaju (`public-catalog-query-params.ts`) i neispravne se zamijene defaultom prije slanja serveru.
  - "Moji termini" (`/client/appointments`, `/client/appointments/:id`, samo pacijent: `myAuthGuard` + `requirePatient` na child rutama) čuvaju filtere (`period`, `status`) i stranicu u URL-u po istom pravilu kao javne liste (`my-appointments-query-params.ts`, uz `readPaging`/`urlValue` iz `public-catalog-query-params.ts`). Status se u URL i zahtjev šalje isto kako ga server vraća (`Scheduled`, `Cancelled`, `Completed`). Link na detalje šalje URL liste kroz router `state` (`listUrl`), a dugme "Nazad na moje termine" ga koristi samo ako je `/client/appointments` ili počinje sa `/client/appointments?`, inače ide na listu bez filtera.
  - "Moj raspored" (`/client/schedule`, #16, samo stomatolog: `myAuthGuard` + `requireDentist`) čuva dan u URL-u (`?date=yyyy-MM-dd`) po istom pravilu kao javne liste: današnji dan (u zoni ordinacije) se briše iz URL-a, neispravan datum postaje danas. "Otkaži" se ne prikazuje kad je prekasno (pravilo u `isTooLateToCancel`, `modules/shared/utils/appointment-cancellation.ts`, zajedničko sa stranicom pacijenta, gdje je dugme samo onemogućeno). `readDateOnly` je u `core/forms/date-only.ts`.
    - zakazivanje (`/book`, #14) je javna ruta bez guarda: koraci usluga → stomatolog → datum i termin rade za svakoga, a potvrda samo za pacijenta (neprijavljen ide na login sa `returnUrl`, admin i stomatolog vide poruku). Izbori se čuvaju u URL-u (`serviceId`, `dentistId`, `date`, `start`): forme su izvor istine, URL se pročita jednom pri otvaranju (`setValue(..., { emitEvent: false })`), a poslije se samo upisuje (`replaceUrl: true`). `start` iz URL-a se izabere samo ako je među slobodnim terminima koje je server vratio; nikad se ne šalje direktno.
  - vremena sa servera su UTC stringovi (`startUtc: string`, ne `Date`) i šalju se nazad netaknuta. Prikazuju se pipeom `clinicTime` u zoni ordinacije (`environment.clinic.timeZoneId`), ne Angularovim `date` pipeom (on prima samo pomak, pa griješi oko ljetnog računanja vremena). Kalendarski dan (`DateOnly`) ide kroz `toDateOnly`, nikad `toISOString()`.
  - `environment.clinic` (zona, `maxBookingDaysAhead`) mora odgovarati sekciji `Clinic` u `appsettings.json`, u sva tri environment fajla. Granica raspona free-slots (14 dana) je u `booking-constraints.ts`, kao `FreeSlotCalculator.MaxRangeDays`.
  - greška pri zakazivanju: 409 → poruka servera, povratak na izbor termina i ponovno učitavanje slobodnih termina; 404 → povratak na prvi korak. 401 i 403 rješavaju interceptori.
  - pomjeranje termina (#58) je modal (`RescheduleAppointmentDialogComponent`, MatDialog) na detaljima termina; dugme "Pomjeri termin" je vidljivo i onemogućeno pod istim uslovima kao "Otkaži termin". Modal dobija podatke kroz `data` (`MAT_DIALOG_DATA`) i sam šalje POST: pri 409 ostaje otvoren, prikaže poruku servera i ponovo učita slotove. `afterClosed()` vraća `true` samo pri uspjehu, pa stranica prikaže poruku i ponovo učita detalje. Grupisanje slotova po danu je u `groupSlotsByDay` (`modules/shared/utils/slot-days.ts`).
  - završetak posjete (#17) je modal (`CompleteAppointmentDialogComponent`) na "Moj raspored"; dugme "Završi posjetu" se prikazuje samo za Scheduled termin koji je počeo (`hasAppointmentStarted`, `modules/shared/utils/appointment-completion.ts`). Modal sam šalje POST (`submit$` + `switchMap`, `catchError` unutar `switchMap`): 400 → `applyServerErrors` ispod polja, 409 → poruka na vrhu i ponovno učitavanje aktivnih usluga (red s neaktivnom uslugom dobija `serviceUnavailable`). `afterClosed()` vraća `true` samo pri uspjehu; dok je modal otvoren (`completingId`), dugmad "Završi" i "Otkaži" su onemogućena. Aktivne usluge dolaze iz `GET api/public/services` (`allItemsPaging`).
  - račun (#20) je kartica na detaljima termina pacijenta (`/client/appointments/:id`), samo za Completed; učitava se poslije detalja (`getInvoice`). 404 → "Račun nije dostupan." bez toasta (stari završeni termini nemaju račun); 401/403 rješavaju interceptori. Obračun na računu (stavke, popust, ukupno) je uvijek u KM (`| number: '1.2-2'` + " KM"); i iznos u valuti računa (#23) ide kroz `number`. Nikad kroz `money`, jer on preračunava u valutu izabranu u headeru.
  - plaćanje (#22, #23) je na kartici "Račun". Za `Unpaid` toggle valute (`currencyControl`, `FormControl`) uvijek pokazuje valutu računa (`invoice.currencyCode`), a ne lokalni izbor (BAM se prikazuje kao "KM"). Klik na drugu valutu odmah šalje `PUT .../invoice/currency`, pa u istom lancu ponovo učita račun (`switchMap(getInvoice)`). Dok to traje (`isChangingCurrency`) ili traje plaćanje (`isPaying`), toggle je onemogućen kroz `disable()`/`enable()` (bez `[disabled]` na reactive kontroli), a "Plati" kroz `[disabled]`. Poslije svakog učitavanja i svake greške: `setValue(invoice.currencyCode, { emitEvent: false })` (`syncCurrencyControl`), jer `[value]` binding ne vrati toggle kad server vrati istu valutu. Greška PUT-a: 404 → "Račun nije dostupan.", ostalo → toast i ponovno učitavanje. Blok "Za platiti" prikazuje `amountInCurrency` u valuti računa, a za valutu koja nije BAM i iznos u KM i kurs s datumom `rateValidFromUtc` (`clinicTime: 'date'`). "Plati" šalje `invoice.currencyCode` (409 ako je valuta u međuvremenu promijenjena), s potvrdom kroz `DialogHelperService.confirm` (iznos u valuti računa, za ne-BAM i KM u zagradi). 201 → toast i ponovno učitavanje, 409 → poruka servera i ponovno učitavanje, 404 → "Račun nije dostupan.". Blok "Plaćeno" čita iz `invoice.payment`, ne iz polja računa (stari računi plaćeni u EUR u #22 na računu imaju BAM). Blok "Plaćeno" prikazuje i dobijene bodove (`+{{ payment.pointsAwarded }}`, prikazuje se i 0). Sve kroz `number`, nikad `money`.

## Način rada (git)

- Jedan issue = jedna grana = jedan pull request. Grana se zove `<broj>-kratak-opis` (npr. `12-slobodni-termini`).
- Nikad se ne radi direktno na `main` (osim ovog fajla).
- Commit poruka počinje brojem issuea, npr. "#12 - Potvrda termina". Pull request u opisu ima `Closes #<broj>`, opis šta je urađeno i kako je testirano.
- Ne praviš commit ni push sam. To radim ja.
- U commit ulaze samo fajlovi ili folderi koji pripadaju issueu (npr. `git add Market.Backend`), nikad `git add .`. Prije i poslije `git add` provjeravam `git status`.
- `package-lock.json` ulazi u commit samo kad je izmjena namjerna: popravka lock fajla (#3) ili dodavanje, uklanjanje ili nadogradnja paketa. Inače ga vraćam sa `git restore Market.Frontend/package-lock.json`.
- Prije izmjene koda predloži plan i sačekaj potvrdu.

## Dijagrami

ER dijagram je u `dokumenti/er-dijagram.png`. Ako se promijene entiteti, podsjeti me da ga ažuriram. Izvor je `dokumenti/er-dijagram.dot` (Graphviz); slika se pravi iz njega.

## Pravila za tebe

- Objašnjavaj jednostavnim jezikom šta si uradio i zašto. Moram razumjeti svaki red koda, jer se odbrana radi pismeno, bez interneta, bez AI alata i bez pristupa projektu.
- Smiješ dodati migraciju (`dotnet ef migrations add`) i pokazati mi njen `Up`. Pitaj me prije brisanja baze, `dotnet ef database update` ili ručne izmjene fajla migracije.
- Poslije izmjena pokreni `dotnet build`, `dotnet test` i/ili `npm run build`, zavisno šta je mijenjano.
- Na kraju napiši spisak kreiranih i izmijenjenih fajlova.
- Kad se promijeni odluka ili pravilo, predloži izmjenu ovog fajla.
