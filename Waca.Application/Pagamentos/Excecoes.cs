namespace Waca.Application.Pagamentos;

/// <summary>O pagamento não existe nessa vaquinha.</summary>
public sealed class PagamentoNaoEncontradoException : Exception
{
    public PagamentoNaoEncontradoException() : base("Pagamento não encontrado.")
    {
    }
}

/// <summary>O pagamento já foi decidido (confirmado ou recusado) e não pode mais mudar.</summary>
public sealed class PagamentoNaoPendenteException : Exception
{
    public PagamentoNaoPendenteException() : base("O pagamento não está aguardando confirmação.")
    {
    }
}

/// <summary>O valor excede o disponível da participação (Confirmado + Em análise não pode passar da cota).</summary>
public sealed class ValorExcedeDisponivelException : Exception
{
    public ValorExcedeDisponivelException() : base("O valor excede o disponível da participação.")
    {
    }
}
