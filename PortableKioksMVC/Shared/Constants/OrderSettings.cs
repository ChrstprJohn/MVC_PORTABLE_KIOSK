#nullable disable // Legacy domain models and repository null contracts.
namespace PortableKiosk.Shared.Constants
{
    public static class OrderSettings
    {
        // Orders created before ExpiresAt was stored retain the original 30-minute policy.
        public const int LegacyPendingPaymentExpiryMinutes = 30;

    }
}
