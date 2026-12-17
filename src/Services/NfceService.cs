using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using api_finances.src.Interfaces;
using api_finances.src.Models.Base;
using api_finances.src.Models.Nfce;
using api_finances.src.Requests;

namespace api_finances.src.Services
{
    public partial class NfceService(IHttpClientFactory httpClientFactory) : INfceService
    {
        private static readonly CultureInfo PtBrCulture = new("pt-BR");

        public async Task<ResponseApi<NfceImportResult?>> ImportFromQrCodeAsync(ImportNfceRequest request)
        {
            try
            {
                string rawInput = (request.QrCodeOrUrl ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(rawInput))
                {
                    return new(null, 400, "Informe a URL do QR Code ou a chave de acesso da NF.");
                }

                string state = string.IsNullOrWhiteSpace(request.State) ? "BA" : request.State.Trim().ToUpperInvariant();
                if (state != "BA")
                {
                    return new(null, 400, $"Estado '{state}' ainda não suportado. No momento apenas Bahia (BA) está habilitado.");
                }

                (string targetUrl, string accessKey, string? validationError) = ResolveBahiaUrl(rawInput);
                if (!string.IsNullOrEmpty(validationError))
                {
                    return new(null, 400, validationError);
                }

                HttpClient client = httpClientFactory.CreateClient("NfceClient");
                client.Timeout = TimeSpan.FromSeconds(25);

                using HttpRequestMessage httpRequest = new(HttpMethod.Get, targetUrl);
                httpRequest.Headers.TryAddWithoutValidation(
                    "User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36"
                );
                httpRequest.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                httpRequest.Headers.TryAddWithoutValidation("Accept-Language", "pt-BR,pt;q=0.9,en-US;q=0.8,en;q=0.7");

                using HttpResponseMessage response = await client.SendAsync(httpRequest);
                if (!response.IsSuccessStatusCode)
                {
                    return new(null, 502, $"A SEFAZ-BA retornou status {(int)response.StatusCode} ao consultar a nota.");
                }

                string html = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrWhiteSpace(html))
                {
                    return new(null, 502, "A SEFAZ-BA retornou uma resposta vazia.");
                }

                if (ContainsCaptchaOrBlock(html))
                {
                    return new(
                        null,
                        422,
                        "A consulta na SEFAZ-BA exigiu validação anti-robô (CAPTCHA) para esta URL/chave. Tente ler o QR Code completo do cupom."
                    );
                }

                NfceImportResult? parsed = ParseBahiaHtml(html, accessKey);
                if (parsed is null || parsed.Items.Count == 0)
                {
                    return new(
                        null,
                        422,
                        "Não foi possível localizar os itens da nota fiscal na página da SEFAZ-BA. Verifique se o QR Code é válido."
                    );
                }

                return new(parsed, 200, "Nota fiscal importada com sucesso.");
            }
            catch (TaskCanceledException)
            {
                return new(null, 504, "Tempo esgotado ao consultar a SEFAZ-BA. Tente novamente.");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Erro ao importar NF: {ex.Message}");
            }
        }

        private static (string url, string accessKey, string? error) ResolveBahiaUrl(string rawInput)
        {
            string digitsOnly = DigitsOnlyRegex().Replace(rawInput, "");

            if (Uri.TryCreate(rawInput, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                if (!uri.Host.Contains("sefaz.ba.gov.br", StringComparison.OrdinalIgnoreCase))
                {
                    return ("", "", "Esta URL não pertence à SEFAZ-BA. No momento o estado está fixado em Bahia (BA).");
                }

                string keyFromQuery = ExtractAccessKey(rawInput);
                return (uri.ToString(), keyFromQuery, null);
            }

            if (digitsOnly.Length == 44)
            {
                if (!digitsOnly.StartsWith("29", StringComparison.Ordinal))
                {
                    return ("", "", "Chave de acesso não pertence ao estado da Bahia (código UF 29).");
                }

                string url = $"http://nfe.sefaz.ba.gov.br/servicos/nfce/modulos/geral/NFCEC_consulta_chave_acesso.aspx?p={digitsOnly}|2|1";
                return (url, digitsOnly, null);
            }

            return ("", "", "QR Code ou chave inválida. Escaneie o QR Code da NFC-e ou informe a chave de acesso com 44 dígitos.");
        }

        private static string ExtractAccessKey(string input)
        {
            Match match = AccessKeyRegex().Match(input);
            return match.Success ? match.Value : string.Empty;
        }

        private static bool ContainsCaptchaOrBlock(string html)
        {
            string lower = html.ToLowerInvariant();
            return lower.Contains("g-recaptcha")
                || lower.Contains("h-captcha")
                || lower.Contains("hcaptcha")
                || lower.Contains("não sou um robô")
                || lower.Contains("nao sou um robo");
        }

        private static NfceImportResult? ParseBahiaHtml(string rawHtml, string fallbackAccessKey)
        {
            string html = ExtractEmbeddedTableHtmlIfNeeded(rawHtml);

            string tableContent = ExtractTagBlockById(html, "table", "tabResult");
            if (string.IsNullOrWhiteSpace(tableContent))
            {
                return null;
            }

            List<NfceItemDto> items = [];
            foreach (Match rowMatch in TableRowRegex().Matches(tableContent))
            {
                string rowHtml = rowMatch.Value;
                string description = CleanHtmlText(ExtractSpanByClass(rowHtml, "txtTit"));
                if (string.IsNullOrWhiteSpace(description))
                {
                    continue;
                }

                string codeRaw = CleanHtmlText(ExtractSpanByClass(rowHtml, "codigo"));
                string code = DigitsOnlyRegex().Match(codeRaw).Value;

                string qtyRaw = CleanHtmlText(FirstNonEmpty(
                    ExtractSpanByClass(rowHtml, "Rqtd"),
                    ExtractSpanByClass(rowHtml, "qTD")
                ));
                decimal quantity = ParsePtBrDecimal(qtyRaw);
                if (quantity <= 0) quantity = 1;

                string unitRaw = CleanHtmlText(FirstNonEmpty(
                    ExtractSpanByClass(rowHtml, "RUN"),
                    ExtractSpanByClass(rowHtml, "un")
                ));
                string unit = ExtractUnit(unitRaw);

                string unitPriceRaw = CleanHtmlText(FirstNonEmpty(
                    ExtractSpanByClass(rowHtml, "RvlUnit"),
                    ExtractSpanByClass(rowHtml, "val")
                ));
                decimal unitPrice = ParsePtBrDecimal(unitPriceRaw);

                string totalPriceRaw = CleanHtmlText(ExtractSpanByClass(rowHtml, "valor"));
                decimal totalPrice = ParsePtBrDecimal(totalPriceRaw);
                if (totalPrice <= 0 && unitPrice > 0)
                {
                    totalPrice = Math.Round(unitPrice * quantity, 2);
                }

                items.Add(new NfceItemDto
                {
                    Code = code,
                    Description = description,
                    Quantity = quantity,
                    Unit = unit,
                    UnitPrice = unitPrice,
                    TotalPrice = totalPrice
                });
            }

            if (items.Count == 0)
            {
                return null;
            }

            string issuerName = CleanHtmlText(FirstNonEmpty(
                ExtractElementById(html, "u20"),
                ExtractSpanByClass(html, "txtTopo")
            ));

            decimal totalValue = ExtractTotalValue(html, items);
            decimal discountValue = ExtractDiscountValue(html);
            DateTime? issuedAt = ExtractIssuedAt(html);

            string accessKey = fallbackAccessKey;
            if (string.IsNullOrWhiteSpace(accessKey))
            {
                string keyText = CleanHtmlText(ExtractSpanByClass(html, "chave"));
                accessKey = DigitsOnlyRegex().Replace(keyText, "");
            }

            return new NfceImportResult
            {
                State = "BA",
                AccessKey = accessKey,
                IssuerName = issuerName,
                IssuedAt = issuedAt,
                TotalValue = totalValue,
                DiscountValue = discountValue,
                Items = items
            };
        }

        private static string ExtractEmbeddedTableHtmlIfNeeded(string rawHtml)
        {
            if (rawHtml.Contains("id=\"tabResult\"", StringComparison.OrdinalIgnoreCase) ||
                rawHtml.Contains("id='tabResult'", StringComparison.OrdinalIgnoreCase))
            {
                return rawHtml;
            }

            Match scriptTable = EmbeddedTableRegex().Match(rawHtml);
            if (!scriptTable.Success)
            {
                return rawHtml;
            }

            string unescaped = scriptTable.Value
                .Replace("\\r", "")
                .Replace("\\n", "")
                .Replace("\\t", "")
                .Replace("\\\"", "\"")
                .Replace("\\/", "/");

            return rawHtml + "\n" + unescaped;
        }

        private static decimal ExtractTotalValue(string html, List<NfceItemDto> items)
        {
            Match payableMatch = PayableValueRegex().Match(html);
            if (payableMatch.Success)
            {
                decimal val = ParsePtBrDecimal(payableMatch.Groups[1].Value);
                if (val > 0) return val;
            }

            Match totalMatch = TotalValueRegex().Match(html);
            if (totalMatch.Success)
            {
                decimal val = ParsePtBrDecimal(totalMatch.Groups[1].Value);
                if (val > 0) return val;
            }

            return Math.Round(items.Sum(i => i.TotalPrice), 2);
        }

        private static decimal ExtractDiscountValue(string html)
        {
            Match discountMatch = DiscountValueRegex().Match(html);
            if (discountMatch.Success)
            {
                return ParsePtBrDecimal(discountMatch.Groups[1].Value);
            }
            return 0;
        }

        private static DateTime? ExtractIssuedAt(string html)
        {
            string plain = CleanHtmlText(html);
            Match match = EmissionDateRegex().Match(plain);
            if (!match.Success) return null;

            string dateStr = match.Groups[1].Value;
            if (DateTime.TryParseExact(
                dateStr,
                ["dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm"],
                PtBrCulture,
                DateTimeStyles.None,
                out DateTime dt))
            {
                return dt;
            }

            return null;
        }

        private static string ExtractTagBlockById(string html, string tagName, string id)
        {
            string pattern = $@"<{tagName}\b[^>]*\bid\s*=\s*[""']{Regex.Escape(id)}[""'][^>]*>([\s\S]*?)</{tagName}>";
            Match match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
            return match.Success ? match.Value : string.Empty;
        }

        private static string ExtractElementById(string html, string id)
        {
            string pattern = $@"<[a-z0-9]+\b[^>]*\bid\s*=\s*[""']{Regex.Escape(id)}[""'][^>]*>([\s\S]*?)</[a-z0-9]+>";
            Match match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private static string ExtractSpanByClass(string html, string className)
        {
            string pattern = $@"<(?:span|div)\b[^>]*\bclass\s*=\s*[""'][^""']*\b{Regex.Escape(className)}\b[^""']*[""'][^>]*>([\s\S]*?)</(?:span|div)>";
            Match match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private static string CleanHtmlText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string noTags = HtmlTagRegex().Replace(raw, " ");
            string decoded = WebUtility.HtmlDecode(noTags);
            return MultiWhitespaceRegex().Replace(decoded, " ").Trim();
        }

        private static decimal ParsePtBrDecimal(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            Match match = NumberTokenRegex().Match(raw);
            if (!match.Success) return 0;

            string token = match.Value;
            if (decimal.TryParse(token, NumberStyles.Number, PtBrCulture, out decimal parsed))
            {
                return parsed;
            }
            return 0;
        }

        private static string ExtractUnit(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "UN";
            string cleaned = raw.Replace("UN:", "", StringComparison.OrdinalIgnoreCase).Trim();
            return string.IsNullOrWhiteSpace(cleaned) ? "UN" : cleaned;
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return string.Empty;
        }

        [GeneratedRegex(@"\D+")]
        private static partial Regex DigitsOnlyRegex();

        [GeneratedRegex(@"\b\d{44}\b")]
        private static partial Regex AccessKeyRegex();

        [GeneratedRegex(@"<tr\b[^>]*>[\s\S]*?</tr>", RegexOptions.IgnoreCase)]
        private static partial Regex TableRowRegex();

        [GeneratedRegex(@"<table[^>]*tabResult[\s\S]*?</table>", RegexOptions.IgnoreCase)]
        private static partial Regex EmbeddedTableRegex();

        [GeneratedRegex(@"Valor\s+a\s+pagar\s*R\$[\s\S]{0,120}?<span[^>]*class\s*=\s*[""'][^""']*totalNumb[^""']*[""'][^>]*>([\d.,]+)</span>", RegexOptions.IgnoreCase)]
        private static partial Regex PayableValueRegex();

        [GeneratedRegex(@"Valor\s+total\s*R\$[\s\S]{0,120}?<span[^>]*class\s*=\s*[""'][^""']*totalNumb[^""']*[""'][^>]*>([\d.,]+)</span>", RegexOptions.IgnoreCase)]
        private static partial Regex TotalValueRegex();

        [GeneratedRegex(@"Descontos\s*R\$[\s\S]{0,120}?<span[^>]*class\s*=\s*[""'][^""']*totalNumb[^""']*[""'][^>]*>([\d.,]+)</span>", RegexOptions.IgnoreCase)]
        private static partial Regex DiscountValueRegex();

        [GeneratedRegex(@"Emiss[aã]o:\s*(\d{2}/\d{2}/\d{4}\s+\d{2}:\d{2}(?::\d{2})?)", RegexOptions.IgnoreCase)]
        private static partial Regex EmissionDateRegex();

        [GeneratedRegex(@"<[^>]+>")]
        private static partial Regex HtmlTagRegex();

        [GeneratedRegex(@"\s+")]
        private static partial Regex MultiWhitespaceRegex();

        [GeneratedRegex(@"\d+(?:\.\d{3})*(?:,\d+)?")]
        private static partial Regex NumberTokenRegex();
    }
}
