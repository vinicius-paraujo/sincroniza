namespace Sincroniza.Core.Currency {
    public enum CurrencyKind : byte { Geo, Essence, SpentEssence, Bank }

    public enum WalletOperation : byte { Change, Spend, Deposit, Withdraw, Death, CompletePayment, CancelPayment }
}
