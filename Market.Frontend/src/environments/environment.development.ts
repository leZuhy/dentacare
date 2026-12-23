// DEVELOPMENT – koristi se za `ng serve` i `ng build --configuration development`.
// Angular ovim fajlom zamjenjuje environment.ts (vidi "fileReplacements" u angular.json).
// Ne importuj ga direktno – u kodu uvijek importuj 'environments/environment'.
export const environment = {
  production: false,
  // Market.API lokalno; ako backend pokrećeš samo na http-u: http://localhost:5100
  apiUrl: 'https://localhost:7100',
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
