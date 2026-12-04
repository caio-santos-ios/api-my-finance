using api_finances.src.Models;

namespace api_finances.src.Shared.Utils
{
    public static class DefaultBanksCatalog
    {
        public static List<GenericTable> BuildDefaultBanksAndBrokers(string userId) =>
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
    }
}
