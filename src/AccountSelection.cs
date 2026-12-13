namespace KorvaneZAP;

public enum ZapAccount { Personal, Business }

public static class AccountInfo
{
    public static string Label(ZapAccount account) => account switch
    {
        ZapAccount.Business => "WhatsApp Business",
        _ => "WhatsApp"
    };
}

public sealed class AccountSelection
{
    public ZapAccount Active { get; private set; }
    public bool BusinessEnabled { get; private set; }
    public bool BusinessActive => Active == ZapAccount.Business;

    public AccountSelection(bool businessEnabled, bool businessActive)
    {
        // Business ativo implica Business habilitado; estado inconsistente é normalizado.
        BusinessEnabled = businessEnabled || businessActive;
        Active = businessActive ? ZapAccount.Business : ZapAccount.Personal;
    }

    /// <summary>Retorna true se a seleção mudou. Escolher Business o habilita.</summary>
    public bool Select(ZapAccount account)
    {
        if (account is not (ZapAccount.Personal or ZapAccount.Business)) throw new ArgumentOutOfRangeException(nameof(account));
        if (account == ZapAccount.Business) BusinessEnabled = true;
        if (account == Active) return false;
        Active = account;
        return true;
    }

    /// <summary>
    /// Chamar quando a inicialização assíncrona falhar, passando a conta ativa antes de Select.
    /// Só reverte se Business ainda estiver selecionado e a anterior era Personal.
    /// BusinessEnabled é mantido para nova tentativa.
    /// </summary>
    public bool RollbackIfBusiness(ZapAccount previous)
    {
        if (Active != ZapAccount.Business || previous != ZapAccount.Personal) return false;
        Active = ZapAccount.Personal;
        return true;
    }
}