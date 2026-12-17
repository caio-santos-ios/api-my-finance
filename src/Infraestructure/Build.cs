using api_finances.src.Interfaces;
using api_finances.src.Repository;
using api_finances.src.Services;
using api_finances.src.Infraestructure;
using api_finances.src.Helpers;
using CloudinaryDotNet;
using MongoDB.Driver;
using api_finances.src.Works;

namespace api_finances.src.Configuration
{
    public static class Build
    {
        public static void AddBuilderConfiguration(this WebApplicationBuilder builder)
        {
            AppDbContext.ConnectionString = Environment.GetEnvironmentVariable("CONNECTION_STRING") ?? "";
            AppDbContext.DatabaseName = Environment.GetEnvironmentVariable("DATABASE_NAME") ?? "";
            AppDbContext.IsSSL = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("IS_SSL"))
                && Convert.ToBoolean(Environment.GetEnvironmentVariable("IS_SSL"));
        }

        public static void AddContext(this WebApplicationBuilder builder)
        {
            builder.Services.AddSingleton<AppDbContext>();
            builder.Services.AddSingleton<IMongoDatabase>(sp => sp.GetRequiredService<AppDbContext>().Database);
        }

        public static void AddBuilderHelpers(this WebApplicationBuilder builder)
        {
            builder.Services.AddHttpClient<MailHelper>();
            builder.Services.AddTransient<UploadHelper>();
        }

        public static void AddBuilderServices(this WebApplicationBuilder builder)
        {
            builder.Services.AddTransient<IAuthService, AuthService>();

            builder.Services.AddTransient<IUserService, UserService>();
            builder.Services.AddTransient<IUserRepository, UserRepository>();

            builder.Services.AddTransient<IGenericTableService, GenericTableService>();
            builder.Services.AddTransient<IGenericTableRepository, GenericTableRepository>();

            builder.Services.AddTransient<IAttachmentService, AttachmentService>();
            builder.Services.AddTransient<IAttachmentRepository, AttachmentRepository>();

            builder.Services.AddTransient<ICategoryService, CategoryService>();
            builder.Services.AddTransient<ICategoryRepository, CategoryRepository>();

            builder.Services.AddTransient<IDashboardService, DashboardService>();
            builder.Services.AddTransient<IDashboardRepository, DashboardRepository>();

            builder.Services.AddTransient<IOperationService, OperationService>();
            builder.Services.AddTransient<IOperationRepository, OperationRepository>();

            builder.Services.AddTransient<IBankService, BankService>();
            builder.Services.AddTransient<IBankRepository, BankRepository>();

            builder.Services.AddTransient<IImportationService, ImportationService>();
            builder.Services.AddTransient<IImportationRepository, ImportationRepository>();

            builder.Services.AddTransient<IBudgetService, BudgetService>();
            builder.Services.AddTransient<IBudgetRepository, BudgetRepository>();

            builder.Services.AddTransient<IAssetService, AssetService>();
            builder.Services.AddTransient<IAssetRepository, AssetRepository>();
            builder.Services.AddTransient<IAssetValuationRepository, AssetValuationRepository>();

            builder.Services.AddTransient<IDebtService, DebtService>();
            builder.Services.AddTransient<IDebtRepository, DebtRepository>();
            builder.Services.AddTransient<IDebtPaymentRepository, DebtPaymentRepository>();

            builder.Services.AddTransient<IPatrimonyService, PatrimonyService>();

            builder.Services.AddTransient<ILifeCostRepository, LifeCostRepository>();
            builder.Services.AddTransient<ILifeCostService, LifeCostService>();

            builder.Services.AddTransient<IInvestmentAssetRepository, InvestmentAssetRepository>();
            builder.Services.AddTransient<IInvestmentTransactionRepository, InvestmentTransactionRepository>();
            builder.Services.AddHttpClient<IQuoteProvider, BrapiQuoteProvider>();
            builder.Services.AddTransient<IInvestmentService, InvestmentService>();

            builder.Services.AddTransient<IRecurringTransactionService, RecurringTransactionService>();
            builder.Services.AddTransient<IRecurringTransactionRepository, RecurringTransactionRepository>();

            builder.Services.AddTransient<IGoalRepository, GoalRepository>();
            builder.Services.AddTransient<IGoalService, GoalService>();

            builder.Services.AddTransient<ITaxRepository, TaxRepository>();
            builder.Services.AddTransient<ITaxService, TaxService>();

            builder.Services.AddHttpClient();
            builder.Services.AddHttpClient("NfceClient")
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    UseCookies = true,
                    CookieContainer = new System.Net.CookieContainer(),
                    AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
                });
            builder.Services.AddTransient<INfceService, NfceService>();
            builder.Services.AddTransient<IAiService, AiService>();
            builder.Services.AddTransient<ICreditCardService, CreditCardService>();

            builder.Services.AddHostedService<InstallCollectionsUserWork>();
            builder.Services.AddHostedService<RecurringOperationsWork>();
            builder.Services.AddHostedService<QuotesUpdateWork>();

            Account account = new(
                Environment.GetEnvironmentVariable("CLOUDINARY_CLOUD_NAME"),
                Environment.GetEnvironmentVariable("CLOUDINARY_API_KEY"),
                Environment.GetEnvironmentVariable("CLOUDINARY_API_SECRET")
            );
            builder.Services.AddSingleton(new Cloudinary(account));
        }
    }
}
