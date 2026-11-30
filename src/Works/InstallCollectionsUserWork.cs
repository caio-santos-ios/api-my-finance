using api_finances.src.Infraestructure;
using api_finances.src.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace api_finances.src.Works
{
    public class InstallCollectionsUserWork(IServiceProvider serviceProvider, ILogger<InstallCollectionsUserWork> _logger) : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(120);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessDueNotifications(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro no background worker de instalar collections dos usuários.");
                }

                await Task.Delay(CheckInterval, stoppingToken);
            }
        }

        private async Task ProcessDueNotifications(CancellationToken ct)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await InstallCollectionsAsync(context);
        }

        private async Task InstallCollectionsAsync(AppDbContext context)
        {
            List<User> users = await context.Users
                .Find(x => !x.Deleted && !x.Blocked && !x.InstallCollections)
                .ToListAsync();

            if (users.Count == 0) return;

            foreach (User user in users)
            {
                try
                {
                    List<GenericTable> banks = BuildDefaultBanksAndBrokers(user.Id);
                    await context.GenericTables.InsertManyAsync(banks);

                    bool hasCategories = await context.Categories
                        .Find(x => x.CreatedBy == user.Id && !x.Deleted)
                        .AnyAsync();

                    if (!hasCategories)
                    {
                        List<Category> categories = BuildDefaultCategories(user.Id);
                        await context.Categories.InsertManyAsync(categories);
                    }

                    user.InstallCollections = true;
                    await context.Users.ReplaceOneAsync(x => x.Id.Equals(user.Id), user);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Falha ao atualizar usuário {Id}", user.Id);
                }
            }
        }

        private static List<GenericTable> BuildDefaultBanksAndBrokers(string userId) =>
        [
            // Bancos digitais e tradicionais
            new() { Code = "nubank", Name = "Nubank", Table = "types-banks", CreatedBy = userId },
            new() { Code = "nubank-pj", Name = "Nubank Empresas", Table = "types-banks", CreatedBy = userId },
            new() { Code = "itau", Name = "Itaú", Table = "types-banks", CreatedBy = userId },
            new() { Code = "bradesco", Name = "Bradesco", Table = "types-banks", CreatedBy = userId },
            new() { Code = "banco-do-brasil", Name = "Banco do Brasil", Table = "types-banks", CreatedBy = userId },
            new() { Code = "caixa", Name = "Caixa Econômica Federal", Table = "types-banks", CreatedBy = userId },
            new() { Code = "santander", Name = "Santander", Table = "types-banks", CreatedBy = userId },
            new() { Code = "inter", Name = "Banco Inter", Table = "types-banks", CreatedBy = userId },
            new() { Code = "c6-bank", Name = "C6 Bank", Table = "types-banks", CreatedBy = userId },
            new() { Code = "picpay", Name = "PicPay", Table = "types-banks", CreatedBy = userId },
            new() { Code = "mercado-pago", Name = "Mercado Pago", Table = "types-banks", CreatedBy = userId },
            new() { Code = "pagbank", Name = "PagBank", Table = "types-banks", CreatedBy = userId },
            new() { Code = "btg-pactual", Name = "BTG Pactual", Table = "types-banks", CreatedBy = userId },
            new() { Code = "sicredi", Name = "Sicredi", Table = "types-banks", CreatedBy = userId },
            new() { Code = "sicoob", Name = "Sicoob", Table = "types-banks", CreatedBy = userId },
            new() { Code = "banrisul", Name = "Banrisul", Table = "types-banks", CreatedBy = userId },
            new() { Code = "safra", Name = "Banco Safra", Table = "types-banks", CreatedBy = userId },
            new() { Code = "original", Name = "Banco Original", Table = "types-banks", CreatedBy = userId },
            new() { Code = "neon", Name = "Neon", Table = "types-banks", CreatedBy = userId },
            new() { Code = "next", Name = "Next", Table = "types-banks", CreatedBy = userId },
            new() { Code = "will-bank", Name = "Will Bank", Table = "types-banks", CreatedBy = userId },
            new() { Code = "agibank", Name = "Agibank", Table = "types-banks", CreatedBy = userId },
            new() { Code = "bmg", Name = "Banco BMG", Table = "types-banks", CreatedBy = userId },
            new() { Code = "pan", Name = "Banco Pan", Table = "types-banks", CreatedBy = userId },
            new() { Code = "daycoval", Name = "Banco Daycoval", Table = "types-banks", CreatedBy = userId },
            new() { Code = "brb", Name = "BRB", Table = "types-banks", CreatedBy = userId },

            // Corretoras de valores e investimentos
            new() { Code = "xp", Name = "XP Investimentos", Table = "types-banks", CreatedBy = userId },
            new() { Code = "toro", Name = "Toro Investimentos", Table = "types-banks", CreatedBy = userId },
            new() { Code = "rico", Name = "Rico", Table = "types-banks", CreatedBy = userId },
            new() { Code = "clear", Name = "Clear Corretora", Table = "types-banks", CreatedBy = userId },
            new() { Code = "genial", Name = "Genial Investimentos", Table = "types-banks", CreatedBy = userId },
            new() { Code = "agora", Name = "Ágora Investimentos", Table = "types-banks", CreatedBy = userId },
            new() { Code = "nuinvest", Name = "NuInvest", Table = "types-banks", CreatedBy = userId },
            new() { Code = "orama", Name = "Órama Investimentos", Table = "types-banks", CreatedBy = userId },
            new() { Code = "guide", Name = "Guide Investimentos", Table = "types-banks", CreatedBy = userId },
            new() { Code = "modalmais", Name = "Modalmais", Table = "types-banks", CreatedBy = userId },
            new() { Code = "cm-capital", Name = "CM Capital", Table = "types-banks", CreatedBy = userId },
            new() { Code = "warren", Name = "Warren", Table = "types-banks", CreatedBy = userId },
            new() { Code = "nomad", Name = "Nomad", Table = "types-banks", CreatedBy = userId },
            new() { Code = "avenue", Name = "Avenue", Table = "types-banks", CreatedBy = userId },
            new() { Code = "binance", Name = "Binance", Table = "types-banks", CreatedBy = userId },
            new() { Code = "mercado-bitcoin", Name = "Mercado Bitcoin", Table = "types-banks", CreatedBy = userId },

            // Outros
            new() { Code = "carteira", Name = "Carteira (dinheiro)", Table = "types-banks", CreatedBy = userId },
            new() { Code = "outros", Name = "Outros", Table = "types-banks", CreatedBy = userId }
        ];

        private static List<Category> BuildDefaultCategories(string userId)
        {
            List<Category> list = [];
            DateTime now = DateTime.UtcNow;
            long seq = 0;

            string NextCode() => (++seq).ToString().PadLeft(6, '0');

            void AddGroup(
                string name,
                string type,
                string lifeCostClass,
                string lifeCostRecurrence,
                string irTreatment,
                string? irSubtype,
                (string Name, string? LifeCostClass, string? LifeCostRecurrence, string? IrTreatment, string? IrSubtype)[] subcategories)
            {
                string parentId = ObjectId.GenerateNewId().ToString();
                list.Add(new Category
                {
                    Id = parentId,
                    Name = name,
                    Code = NextCode(),
                    Type = type,
                    ParentId = null,
                    LifeCostClass = lifeCostClass,
                    LifeCostRecurrence = lifeCostRecurrence,
                    IrTreatment = irTreatment,
                    IrSubtype = irSubtype,
                    CreatedBy = userId,
                    CreatedAt = now,
                    UpdatedAt = now,
                    Active = true,
                    Deleted = false
                });

                foreach (var sub in subcategories)
                {
                    list.Add(new Category
                    {
                        Id = ObjectId.GenerateNewId().ToString(),
                        Name = sub.Name,
                        Code = NextCode(),
                        Type = type,
                        ParentId = parentId,
                        LifeCostClass = sub.LifeCostClass ?? lifeCostClass,
                        LifeCostRecurrence = sub.LifeCostRecurrence ?? lifeCostRecurrence,
                        IrTreatment = sub.IrTreatment ?? irTreatment,
                        IrSubtype = sub.IrSubtype ?? irSubtype,
                        CreatedBy = userId,
                        CreatedAt = now,
                        UpdatedAt = now,
                        Active = true,
                        Deleted = false
                    });
                }
            }

            // ================= RECEITAS =================
            AddGroup("Salário", "income", "DISCRETIONARY", "FIXED", "TAXABLE_INCOME", null, [
                ("Salário Mensal", null, null, null, null),
                ("13º Salário", null, null, "EXCLUSIVE_INCOME", null),
                ("Férias", null, null, null, null),
                ("Bônus / PLR", null, "VARIABLE", "EXCLUSIVE_INCOME", null),
                ("Vale / Benefícios", null, null, "EXEMPT_INCOME", null),
            ]);

            AddGroup("Renda Extra", "income", "DISCRETIONARY", "VARIABLE", "TAXABLE_INCOME", null, [
                ("Freelancer", null, null, null, null),
                ("Vendas", null, null, null, null),
                ("Comissões", null, null, null, null),
                ("Aluguel Recebido", null, "FIXED", null, null),
            ]);

            AddGroup("Investimentos", "income", "DISCRETIONARY", "VARIABLE", "EXEMPT_INCOME", null, [
                ("Dividendos", null, null, "EXEMPT_INCOME", null),
                ("JCP", null, null, "EXCLUSIVE_INCOME", null),
                ("Rendimentos Renda Fixa", null, null, "EXCLUSIVE_INCOME", null),
                ("Resgate / Venda de Ativos", null, null, "NONE", null),
            ]);

            AddGroup("Outras Receitas", "income", "DISCRETIONARY", "VARIABLE", "NONE", null, [
                ("Reembolso", null, null, "NONE", null),
                ("Presentes / Doações", null, null, "EXEMPT_INCOME", null),
                ("Cashback", null, null, "NONE", null),
            ]);

            // ================= DESPESAS =================
            AddGroup("Moradia", "expense", "ESSENTIAL", "FIXED", "NONE", null, [
                ("Aluguel", null, null, null, null),
                ("Condomínio", null, null, null, null),
                ("Energia Elétrica", null, "VARIABLE", null, null),
                ("Água", null, "VARIABLE", null, null),
                ("Gás", null, "VARIABLE", null, null),
                ("Internet", null, null, null, null),
                ("IPTU", null, null, null, null),
                ("Manutenção / Reforma", null, "VARIABLE", null, null),
            ]);

            AddGroup("Alimentação", "expense", "ESSENTIAL", "VARIABLE", "NONE", null, [
                ("Supermercado", null, null, null, null),
                ("Feira / Hortifrúti", null, null, null, null),
                ("Padaria", null, null, null, null),
                ("Restaurante", "DISCRETIONARY", null, null, null),
                ("Delivery", "DISCRETIONARY", null, null, null),
            ]);

            AddGroup("Transporte", "expense", "ESSENTIAL", "VARIABLE", "NONE", null, [
                ("Combustível", null, null, null, null),
                ("Uber / App", "DISCRETIONARY", null, null, null),
                ("Transporte Público", null, null, null, null),
                ("Estacionamento / Pedágio", null, null, null, null),
                ("IPVA / Licenciamento", null, "FIXED", null, null),
                ("Seguro Veicular", null, "FIXED", null, null),
                ("Manutenção Veicular", null, null, null, null),
            ]);

            AddGroup("Saúde", "expense", "ESSENTIAL", "VARIABLE", "DEDUCTION", "health", [
                ("Plano de Saúde", null, "FIXED", "DEDUCTION", "health"),
                ("Farmácia", null, null, "NONE", null),
                ("Consultas Médicas", null, null, "DEDUCTION", "health"),
                ("Exames", null, null, "DEDUCTION", "health"),
                ("Dentista", null, null, "DEDUCTION", "health"),
                ("Terapia / Psicólogo", null, null, "DEDUCTION", "health"),
            ]);

            AddGroup("Educação", "expense", "ESSENTIAL", "FIXED", "DEDUCTION", "education", [
                ("Escola / Faculdade", null, null, "DEDUCTION", "education"),
                ("Cursos / Treinamentos", null, "VARIABLE", "NONE", null),
                ("Livros / Material", null, "VARIABLE", "NONE", null),
                ("Idiomas", null, null, "NONE", null),
            ]);

            AddGroup("Lazer", "expense", "DISCRETIONARY", "VARIABLE", "NONE", null, [
                ("Cinema / Shows", null, null, null, null),
                ("Viagens", null, null, null, null),
                ("Bares / Baladas", null, null, null, null),
                ("Hobbies / Jogos", null, null, null, null),
                ("Assinaturas / Streaming", null, "FIXED", null, null),
            ]);

            AddGroup("Compras Pessoais", "expense", "DISCRETIONARY", "VARIABLE", "NONE", null, [
                ("Vestuário / Calçados", null, null, null, null),
                ("Eletrônicos", null, null, null, null),
                ("Casa / Decoração", null, null, null, null),
                ("Cuidados Pessoais", null, null, null, null),
                ("Presentes", null, null, null, null),
            ]);

            AddGroup("Família e Pets", "expense", "ESSENTIAL", "VARIABLE", "NONE", null, [
                ("Filhos / Cuidados", null, null, null, null),
                ("Pets / Veterinário", null, null, null, null),
                ("Pensão Alimentícia", null, "FIXED", "DEDUCTION", "alimony"),
            ]);

            AddGroup("Financeiro e Impostos", "expense", "EXCLUDED", "VARIABLE", "NONE", null, [
                ("Cartão de Crédito", null, null, null, null),
                ("Empréstimos / Financiamentos", null, "FIXED", null, null),
                ("Tarifas Bancárias / IOF", null, null, null, null),
                ("Impostos / Taxas", "ESSENTIAL", null, null, null),
                ("Previdência Privada", "ESSENTIAL", "FIXED", "DEDUCTION", "pension"),
            ]);

            AddGroup("Outros", "expense", "DISCRETIONARY", "VARIABLE", "NONE", null, [
                ("Doações", null, null, null, null),
                ("Despesas Diversas", null, null, null, null),
            ]);

            return list;
        }
    }
}
