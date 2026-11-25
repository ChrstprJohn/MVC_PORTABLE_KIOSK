#nullable disable // Legacy domain models and repository null contracts.
namespace PortableKiosk.Core.Models
{
    public class KioskSettings
    {
        public bool IsAvailable { get; set; }
        public int PendingPaymentExpiryMinutes { get; set; }
    }
}
