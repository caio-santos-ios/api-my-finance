using api_finances.src.Infraestructure;
using api_finances.src.Models;
using MongoDB.Driver;

namespace api_finances.src.Works
{
    public class RecurringOperationsWork(IServiceProvider serviceProvider, ILogger<RecurringOperationsWork> _logger) : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessRecurringOperations(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro no background worker de operações recorrentes.");
                }

                await Task.Delay(CheckInterval, stoppingToken);
            }
        }

        private async Task ProcessRecurringOperations(CancellationToken ct)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await CreateRecurringOperationsAsync(context, ct);
        }

        private async Task CreateRecurringOperationsAsync(AppDbContext context, CancellationToken ct)
        {
            List<Operation> operations = await context.Operations
                .Find(x => !x.Deleted && x.Active && x.Repeat && x.Recurrence != "" && x.Origin != "recurrence")
                .ToListAsync(ct);

            if (operations.Count == 0) return;

            DateTime now = DateTime.UtcNow;
            DateTime today = now.Date;

            foreach (Operation operation in operations)
            {
                try
                {
                    string recurrenceLower = operation.Recurrence.Trim().ToLowerInvariant();
                    if (recurrenceLower is "minute" or "hourly")
                    {
                        DateTime anchorUtc = operation.UpdatedAt != default ? operation.UpdatedAt : operation.CreatedAt;
                        int step = 1;
                        while (true)
                        {
                            DateTime triggerAtUtc = recurrenceLower == "minute"
                                ? anchorUtc.AddMinutes(step)
                                : anchorUtc.AddHours(step);

                            if (triggerAtUtc > now) break;

                            DateTime displayCreatedAt = recurrenceLower == "minute"
                                ? operation.CreatedAt.AddMinutes(step)
                                : operation.CreatedAt.AddHours(step);

                            string originId = $"{operation.Id}-{displayCreatedAt:yyyy-MM-ddTHH:mm}";
                            await EnsureRecurringCopyAsync(context, operation, originId, displayCreatedAt, ct);
                            step++;
                        }
                        continue;
                    }

                    DateTime? nextDate = GetNextDate(operation.CreatedAt.Date, operation.Recurrence);
                    if (nextDate is null) continue;

                    while (nextDate.Value <= today)
                    {
                        string originId = $"{operation.Id}-{nextDate.Value:yyyy-MM-dd}";
                        await EnsureRecurringCopyAsync(context, operation, originId, nextDate.Value, ct);

                        nextDate = GetNextDate(nextDate.Value, operation.Recurrence);
                        if (nextDate is null) break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Falha ao processar operação recorrente {Id}", operation.Id);
                }
            }
        }

        private static async Task EnsureRecurringCopyAsync(
            AppDbContext context,
            Operation operation,
            string originId,
            DateTime createdAt,
            CancellationToken ct)
        {
            bool exists = await context.Operations
                .Find(x => !x.Deleted && x.Origin == "recurrence" && x.OriginId == originId)
                .AnyAsync(ct);

            if (exists) return;

            Operation newOperation = new()
            {
                CategoryId = operation.CategoryId,
                SubcategoryId = operation.SubcategoryId,
                SubcategoryIds = operation.SubcategoryIds,
                BankId = operation.BankId,
                DestinationBankId = operation.DestinationBankId,
                Description = operation.Description,
                Value = operation.Value,
                Type = operation.Type,
                Origin = "recurrence",
                OriginId = originId,
                Repeat = false,
                Planned = operation.Planned,
                ThirdParty = operation.ThirdParty,
                Allocations = operation.Allocations,
                Recurrence = string.Empty,
                PayeeName = operation.PayeeName,
                PayeeDocument = operation.PayeeDocument,
                Active = true,
                CreatedAt = createdAt,
                UpdatedAt = DateTime.UtcNow,
                CreatedBy = operation.CreatedBy,
                UpdatedBy = operation.CreatedBy
            };

            await context.Operations.InsertOneAsync(newOperation, cancellationToken: ct);
        }

        private static DateTime? GetNextDate(DateTime baseDate, string recurrence)
        {
            return recurrence.ToLowerInvariant() switch
            {
                "weekly" => baseDate.AddDays(7),
                "monthly" => baseDate.AddMonths(1),
                "yearly" => baseDate.AddYears(1),
                _ => null
            };
        }
    }
}
