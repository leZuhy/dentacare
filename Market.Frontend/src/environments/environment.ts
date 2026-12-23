// PRODUKCIJA – ovaj fajl koristi `ng build` (default konfiguracija "production").
//
// Za `ng serve` (konfiguracija "development") Angular ga u buildu zamjenjuje fajlom
// environment.development.ts, a za `npm run start:testing` (konfiguracija "testing") fajlom
// environment.testing.ts (vidi "fileReplacements" u angular.json).
//
// Produkcija se ne pokreće lokalno: prije objave postavite apiUrl ispod.
//
// U kodu UVIJEK importuj samo ovaj fajl, nikad .development/.testing direktno:
//   import { environment } from '../../environments/environment';
//
// Sva tri fajla moraju imati ista polja.
export const environment = {
  production: true,
  // TODO: prije deploya postaviti stvarnu adresu produkcijskog API-ja
  apiUrl: 'https://api.example.com',
  // Must match the "Clinic" section in the backend appsettings.json (in all three environment files).
  clinic: {
    timeZoneId: 'Europe/Sarajevo',
    maxBookingDaysAhead: 60,
    cancellationMinHoursBefore: 24,
    // Clinic:PaymentCurrencies; BAM is shown as "KM"
    paymentCurrencies: ['BAM', 'EUR'],
  },
  app: {
    // Must match App:SupportedLanguages in appsettings.json (same order; the first one is the default).
    supportedLanguages: ['bs', 'en'],
  },
};
