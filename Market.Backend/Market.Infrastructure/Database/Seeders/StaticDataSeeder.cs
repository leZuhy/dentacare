using Market.Domain.Entities.Catalog;
using Market.Domain.Entities.Clinic;
using Market.Domain.Entities.Finance;
using Market.Domain.Entities.Loyalty;

namespace Market.Infrastructure.Database.Seeders;

/// <summary>
/// Static (reference) data that every environment needs, including production.
/// It is written into the migration with <c>HasData</c>, so it needs fixed Ids and fixed dates
/// (a value such as <c>DateTime.UtcNow</c> would change the model and create a new migration every time).
/// Demo data for development belongs in <see cref="DynamicDataSeeder"/>.
/// </summary>
public static class StaticDataSeeder
{
    private static readonly DateTime SeedDateUtc = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Seed(ModelBuilder modelBuilder)
    {
        SeedCurrencies(modelBuilder);
        SeedSpecializations(modelBuilder);
        SeedServiceCategories(modelBuilder);
        SeedLoyaltyTiers(modelBuilder);
        SeedClinicSettings(modelBuilder);
    }

    /// <summary>
    /// Currencies and the fixed EUR rate. Rates of the other currencies change every day,
    /// so they are not reference data: in development they come from <see cref="DynamicDataSeeder"/>,
    /// otherwise the administrator enters them (or enables the exchange rate provider).
    /// </summary>
    private static void SeedCurrencies(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CurrencyEntity>().HasData(
            new CurrencyEntity { Id = 1, Code = "BAM", Name = "Konvertibilna marka", Symbol = "KM", DecimalPlaces = 2, IsBase = true, IsEnabled = true, CreatedAtUtc = SeedDateUtc },
            new CurrencyEntity { Id = 2, Code = "EUR", Name = "Euro", Symbol = "€", DecimalPlaces = 2, IsBase = false, IsEnabled = true, CreatedAtUtc = SeedDateUtc },
            new CurrencyEntity { Id = 3, Code = "USD", Name = "Američki dolar", Symbol = "$", DecimalPlaces = 2, IsBase = false, IsEnabled = true, CreatedAtUtc = SeedDateUtc },
            new CurrencyEntity { Id = 4, Code = "CHF", Name = "Švicarski franak", Symbol = "CHF", DecimalPlaces = 2, IsBase = false, IsEnabled = true, CreatedAtUtc = SeedDateUtc },
            new CurrencyEntity { Id = 5, Code = "GBP", Name = "Britanska funta", Symbol = "£", DecimalPlaces = 2, IsBase = false, IsEnabled = true, CreatedAtUtc = SeedDateUtc },
            new CurrencyEntity { Id = 6, Code = "RSD", Name = "Srpski dinar", Symbol = "RSD", DecimalPlaces = 2, IsBase = false, IsEnabled = true, CreatedAtUtc = SeedDateUtc });

        // The KM has been pegged to the euro since 1999 (currency board): 1 EUR = 1.95583 KM.
        modelBuilder.Entity<ExchangeRateEntity>().HasData(
            new ExchangeRateEntity
            {
                Id = 1,
                CurrencyId = 2,
                RateToBase = ExchangeRateEntity.EurRateToBam,
                ValidFromUtc = new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Source = "CBBiH (fiksni kurs)",
                CreatedAtUtc = SeedDateUtc
            });
    }

    //Basic dentist specializations, admin can later add, edit or delete them

    private static void SeedSpecializations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SpecializationEntity>().HasData(
            new SpecializationEntity { Id = 1, Name = "Opća stomatologija", CreatedAtUtc = SeedDateUtc },
            new SpecializationEntity { Id = 2, Name = "Ortodoncija", CreatedAtUtc = SeedDateUtc },
            new SpecializationEntity { Id = 3, Name = "Parodontologija", CreatedAtUtc = SeedDateUtc },
            new SpecializationEntity { Id = 4, Name = "Endodoncija", CreatedAtUtc = SeedDateUtc },
            new SpecializationEntity { Id = 5, Name = "Protetika", CreatedAtUtc = SeedDateUtc },
            new SpecializationEntity { Id = 6, Name = "Oralna hirurgija", CreatedAtUtc = SeedDateUtc },
            new SpecializationEntity { Id = 7, Name = "Pedodoncija", CreatedAtUtc = SeedDateUtc });
    }

    // Basic dental service categories, admin can later add, edit or delete them
    private static void SeedServiceCategories(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ServiceCategoryEntity>().HasData(
            new ServiceCategoryEntity { Id = 1, Name = "Preventiva", CreatedAtUtc = SeedDateUtc },
            new ServiceCategoryEntity { Id = 2, Name = "Restaurativa", CreatedAtUtc = SeedDateUtc },
            new ServiceCategoryEntity { Id = 3, Name = "Endodontski tretmani", CreatedAtUtc = SeedDateUtc },
            new ServiceCategoryEntity { Id = 4, Name = "Hirurgija", CreatedAtUtc = SeedDateUtc },
            new ServiceCategoryEntity { Id = 5, Name = "Protetika", CreatedAtUtc = SeedDateUtc },
            new ServiceCategoryEntity { Id = 6, Name = "Ortodoncija", CreatedAtUtc = SeedDateUtc },
            new ServiceCategoryEntity { Id = 7, Name = "Estetika", CreatedAtUtc = SeedDateUtc });
    }

    // The only row; the admin changes it on the settings page
    private static void SeedClinicSettings(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ClinicSettingsEntity>().HasData(
            new ClinicSettingsEntity
            {
                Id = ClinicSettingsEntity.SingleRowId,
                CancellationMinHoursBefore = 24,
                CreatedAtUtc = SeedDateUtc
            });
    }

    // Bronze is the base tier (0 points): every new patient starts there
    private static void SeedLoyaltyTiers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LoyaltyTierEntity>().HasData(
            new LoyaltyTierEntity { Id = 1, Name = "Bronze", MinPoints = 0, DiscountPercent = 0m, CreatedAtUtc = SeedDateUtc },
            new LoyaltyTierEntity { Id = 2, Name = "Silver", MinPoints = 500, DiscountPercent = 5m, CreatedAtUtc = SeedDateUtc },
            new LoyaltyTierEntity { Id = 3, Name = "Gold", MinPoints = 1500, DiscountPercent = 10m, CreatedAtUtc = SeedDateUtc });
    }
}
