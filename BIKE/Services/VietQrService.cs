using Microsoft.Extensions.Options;
using BIKE.Models;
using System.Web;

namespace BIKE.Services
{
    public class VietQrService
    {
        private readonly VietQrSettings _settings;

        public VietQrService(IOptions<VietQrSettings> settings)
        {
            _settings = settings.Value;
        }

        /// <summary>
        /// Generate VietQR URL for payment
        /// </summary>
        /// <param name="orderCode">Order code to include in transfer content</param>
        /// <param name="amount">Amount in VND</param>
        /// <param name="additionalInfo">Additional information for transfer content</param>
        /// <returns>VietQR image URL</returns>
        public string GenerateQrUrl(string orderCode, decimal amount, string? additionalInfo = null)
        {
            // Validate settings
            if (string.IsNullOrEmpty(_settings.AccountNumber) || _settings.AccountNumber == "0123456789")
            {
                throw new InvalidOperationException("VietQR account number is not configured. Please update appsettings.json");
            }
            
            if (string.IsNullOrEmpty(_settings.BankCode))
            {
                throw new InvalidOperationException("VietQR bank code is not configured");
            }

            // Build transfer content: OrderCode + Additional info
            var transferContent = $"{orderCode}";
            if (!string.IsNullOrEmpty(additionalInfo))
            {
                transferContent += $" {additionalInfo}";
            }

            // Encode transfer content for URL
            var encodedContent = HttpUtility.UrlEncode(transferContent);
            var encodedAccountName = HttpUtility.UrlEncode(_settings.AccountName ?? "");

            // Build VietQR URL
            // Format: https://img.vietqr.io/image/{BANK_ID}-{ACCOUNT_NO}-{TEMPLATE}.png?amount={AMOUNT}&addInfo={CONTENT}&accountName={ACCOUNT_NAME}
            var qrUrl = $"{_settings.ApiUrl}/{_settings.BankCode}-{_settings.AccountNumber}-{_settings.Template}.png" +
                       $"?amount={amount:F0}" +
                       $"&addInfo={encodedContent}" +
                       $"&accountName={encodedAccountName}";

            return qrUrl;
        }

        /// <summary>
        /// Get bank information for display
        /// </summary>
        public (string BankCode, string AccountNumber, string AccountName) GetBankInfo()
        {
            return (_settings.BankCode, _settings.AccountNumber, _settings.AccountName);
        }
    }
}

