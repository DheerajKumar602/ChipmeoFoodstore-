using FoodstoreApi.Infrastructure.Handlers;
using FoodstoreApi.Infrastructure.Repositories;
using FoodstoreApi.Infrastructure.Storage;
using FoodstoreApi.Usecase.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FoodstoreApi.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ITransactionManager, FoodstoreApi.Infrastructure.Data.TransactionManager>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<ISourceRepository, SourceRepository>();
        services.AddScoped<IAddonRepository, AddonRepository>();
        services.AddScoped<IDiscountRepository, DiscountRepository>();
        services.AddScoped<IComboRepository, ComboRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IBlogRepository, BlogRepository>();
        services.AddScoped<IMediaRepository, MediaRepository>();
        services.AddScoped<IPaymentSettingRepository, PaymentSettingRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentIntentRepository, PaymentIntentRepository>();
        services.AddScoped<IPaymentEventRepository, PaymentEventRepository>();
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        services.AddScoped<ISettlementRepository, SettlementRepository>();
        services.AddScoped<IFinanceOperationsRepository, FinanceOperationsRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<IBlogCategoryRepository, BlogCategoryRepository>();
        services.AddScoped<IBlogRevisionRepository, BlogRevisionRepository>();
        services.AddScoped<IBlogBlockRepository, BlogBlockRepository>();
        services.AddScoped<IBlogSettingRepository, BlogSettingRepository>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

        services.AddScoped<IEInvoiceRepository, EInvoiceRepository>();

        var storageProvider = configuration["Storage:Provider"] ?? "AzureBlob";
        if (storageProvider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IObjectStorage, AzureBlobObjectStorage>();
        }
        else if (storageProvider.Equals("S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IObjectStorage, S3ObjectStorage>();
        }
        else
        {
            throw new InvalidOperationException(
                $"Unsupported storage provider '{storageProvider}'. Use 'AzureBlob' or 'S3'.");
        }

        services.AddScoped<IMediaService, MediaHandler>();

        return services;
    }
}
