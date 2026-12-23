// TESTING – lokalno okruženje koje se ponaša kao produkcija (optimizovan build, bez razvojnih
// pomagala, npr. bez popunjenih podataka za prijavu), a radi na vašem računaru:
//   npm run start:testing      (= ng serve --configuration testing)
// Backend se tada pokreće profilom "https-testing" (okruženje Testing, baza Market2026_Testing).
// Angular ovim fajlom zamjenjuje environment.ts (vidi "fileReplacements" u angular.json).
export const environment = {
  production: true,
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
