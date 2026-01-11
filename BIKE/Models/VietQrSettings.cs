namespace BIKE.Models
{
    public class VietQrSettings
    {
        public string BankCode { get; set; } = "970422"; // MB Bank default
        public string AccountNumber { get; set; } = "";
        public string AccountName { get; set; } = "";
        public string Template { get; set; } = "compact"; // compact, compact2, qr_only, print
        public string ApiUrl { get; set; } = "https://img.vietqr.io/image";
    }
}

