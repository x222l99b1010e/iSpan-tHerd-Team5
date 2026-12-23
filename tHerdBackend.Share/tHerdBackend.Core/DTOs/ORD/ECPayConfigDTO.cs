using System;

namespace tHerdBackend.Core.DTOs.ORD
{
    /// <summary>
    /// 綠界金流設定
    /// </summary>
    public class ECPayConfigDTO
    {
        public string MerchantID { get; set; } = string.Empty;
        public string HashKey { get; set; } = string.Empty;
        public string HashIV { get; set; } = string.Empty;
        public string PaymentUrl { get; set; } = string.Empty;
        public string ReturnUrl { get; set; } = string.Empty;
        public string OrderResultUrl { get; set; } = string.Empty;
        public bool IsProduction { get; set; }
    }
}
