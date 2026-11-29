namespace TechExchangeApp.Enums
{
    public enum ContractSignatureType
    {
        BuyerOtpESign         = 1,
        SellerCA_Remote       = 2,
        SellerUSBToken_Local  = 3,
        SellerHSM             = 4,
        SellerOtpESign        = 5,
        BuyerCA_Remote        = 6,
        BuyerUSBToken_Local   = 7,
        BuyerEContract        = 8,  // ký trên eContract MobiFone
        SellerEContract       = 9
    }
}
