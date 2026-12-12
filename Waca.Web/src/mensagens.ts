import { ErroDaApi } from "./api";

/** Mensagem do campo recusado pela API ao emitir um convite. */
export function mensagemDoCampoDoConvite(campo: string | null): string {
  switch (campo) {
    case "nome":
      return "Informe o nome (até 80 caracteres).";
    case "email":
      return "Informe um e-mail válido.";
    case "cota":
      return "A cota deve ser maior que zero, com centavos exatos e de até R$ 10.000,00.";
    default:
      return "Confira os dados do convite.";
  }
}

/** Falha com texto já pronto para a pessoa (por exemplo, uma criação concluída só em parte). */
export class AvisoAoUsuario extends Error {}

/** Traduz o erro da API em texto para a pessoa, sem expor detalhes internos. */
export function mensagemDe(erro: unknown): string {
  if (erro instanceof AvisoAoUsuario) return erro.message;
  // fetch sem resposta (rede) ou espera esgotada.
  if (erro instanceof TypeError || (erro instanceof DOMException && erro.name === "TimeoutError")) {
    return "Sem resposta do servidor. Confira a internet e tente de novo.";
  }
  if (erro instanceof ErroDaApi) {
    switch (erro.codigo) {
      case "senha_atual_incorreta":
        return "A senha atual não confere.";
      case "senha_recusada":
        return "A nova senha precisa de 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial, e ser diferente da atual e do CPF. Senhas muito comuns são recusadas.";
      case "cpf_invalido":
        return "CPF inválido. Confira os números.";
      case "credenciais_invalidas":
        return "E-mail, CPF ou senha inválidos. Verifique seus dados e tente novamente.";
      case "email_nao_confirmado":
        return "Falta confirmar seu e-mail. Abra o link que enviamos para concluir o cadastro.";
      case "link_expirado":
        return "Este link expirou. Peça um novo.";
      case "senha_incorreta":
        return "A senha não confere.";
      case "ja_tem_email":
        return "Sua conta já tem um e-mail de acesso.";
      case "cadastro_invalido":
        return "Confira os dados do cadastro.";
      case "cpf_ja_cadastrado":
        return "Já existe uma conta associada a este CPF.";
      case "cpf_de_acesso":
        return "O CPF de acesso não pode ser alterado pelo perfil.";
      case "sem_permissao_de_administrador":
        return "Apenas o administrador pode fazer isso.";
      case "usuario_invalido":
        return (
          {
            nome: "Informe o nome completo (de 2 a 120 caracteres).",
            cpf: "CPF inválido. Confira os números.",
            senha: "A senha precisa de 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial, e não pode conter o CPF.",
            apelido: "O apelido pode ter até 120 caracteres.",
            telefone: "Informe o telefone com DDD.",
            email: "Informe um e-mail válido.",
            novasenha: "A senha precisa de 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial, e não pode conter o CPF.",
            foto: "A foto deve ser PNG, JPEG ou WebP, com até 1 MB.",
            tipo: "Tipo de chave PIX desconhecido.",
            valor: "Chave PIX inválida para o tipo escolhido.",
          }[erro.campo ?? ""] ?? "Confira os dados informados."
        );
      case "email_invalido":
        return "Confira o e-mail informado.";
      case "codigo_invalido_ou_expirado":
        return "Código inválido ou expirado. Confira o código ou peça um novo.";
      case "nome_invalido":
        return "Informe um nome de até 80 caracteres.";
      case "chave_reutilizada":
        return "Este envio já foi usado com outro nome. Recarregue e tente de novo.";
      case "convite_invalido":
        return mensagemDoCampoDoConvite(erro.campo);
      case "convite_pendente_existente":
        return "Já existe um convite pendente para este e-mail. Revogue o anterior para convidar de novo.";
      case "convite_expirado":
        return "Este convite já expirou e não pode ser revogado.";
      case "perfil_invalido":
        return (
          {
            nome: "Informe seu nome completo (de 2 a 120 caracteres).",
            apelido: "O apelido pode ter até 120 caracteres.",
            email: "Informe um e-mail válido.",
            telefone: "Informe um telefone com DDD, como (11) 91234-5678.",
            cpf: "CPF inválido. Confira os números.",
            valor: "Chave PIX inválida para o tipo escolhido.",
            tipo: "Escolha o tipo da chave.",
            foto: "A foto deve ser PNG, JPEG ou WebP, com até 1 MB.",
          }[erro.campo ?? ""] ?? "Confira os dados informados."
        );
      case "rats_invalido":
        return (
          {
            nome: "Informe um nome de até 80 caracteres.",
            descricao: "Informe o título.",
            data: "Escolha o dia da despesa (não pode ser no futuro).",
            categoria: "Escolha uma categoria.",
            valor: "Informe um valor maior que zero, com centavos exatos.",
            pagador: "Escolha quem pagou.",
            participantes: "Escolha ao menos uma pessoa para dividir.",
            justificativa: "Informe a justificativa.",
            pessoas: "Escolha duas pessoas diferentes.",
            email: "Informe um e-mail válido.",
          }[erro.campo ?? ""] ?? "Confira os dados informados."
        );
      case "acerto_invalido":
        return (
          {
            tipo: "Escolha se é a receber ou a pagar. Parcelas e acertos com pagamento não mudam de tipo.",
            nome: "Informe o nome (até 80 caracteres).",
            frequencia: "Escolha a frequência.",
            intervalodias: "Informe um intervalo de 1 a 365 dias.",
            observacao: "A observação pode ter até 200 caracteres.",
            descricao: "Informe a descrição (até 200 caracteres).",
            data: "Escolha a data.",
            categoria: "Escolha uma categoria.",
            valor: "Informe um valor maior que zero, com centavos exatos.",
            chavepix: "A chave PIX pode ter até 140 caracteres.",
            parcelas: "Informe de 1 a 120 parcelas.",
            entrada: "A entrada deve ser um valor positivo, com centavos exatos e menor que o total.",
            operacao: "Não foi possível identificar a quitação a desfazer.",
          }[erro.campo ?? ""] ?? "Confira os dados informados."
        );
      case "acerto_acima_do_restante":
        return "O valor é maior do que falta. Confira o restante e informe até esse valor.";
      case "acerto_abaixo_do_pago":
        return "O novo valor precisa ser maior do que o já pago.";
      case "acerto_em_aberto":
        return "Este acerto não está quitado.";
      case "quitacao_nao_desfazivel":
        return "Não há quitação que possa ser desfeita neste acerto.";
      case "quitacao_mudou":
        return "A quitação mudou desde que você abriu esta tela. Atualize e confira de novo.";
      case "acerto_baixado":
        return "Este acerto já foi baixado.";
      case "ja_estornada":
        return "Este lançamento já foi cancelado.";
      case "ja_convidado":
        return "Essa pessoa já participa ou já tem um convite pendente.";
      case "usuario_nao_cadastrado":
        return "O convite só pode ser enviado para usuários existentes. Esta pessoa ainda não tem conta no Waca.";
      case "waquinha_invalida":
        return {
          categoria: "Escolha uma categoria da lista.",
          imagem: "A imagem deve ser PNG, JPEG ou WebP válida.",
          valorprospectado: "O valor estimado deve ser maior que zero, com centavos exatos.",
          cotaporparticipante: "A cota deve ser maior que zero, com centavos exatos e de até R$ 10.000,00.",
        }[erro.campo ?? ""] ?? "A descrição pode ter até 500 caracteres.";
      case "chave_pix_repetida":
        return "Você já cadastrou esta chave.";
      case "chave_pix_limite":
        return "Você pode cadastrar até 5 chaves PIX.";
      case "cota_invalida":
        return "A cota deve ser maior que zero, com centavos exatos e de até R$ 10.000,00.";
      case "cota_abaixo_do_comprometido":
        return "A nova cota é menor que o valor que esta pessoa já pagou.";
      case "participante_nao_encontrado":
        return "Não encontramos este participante.";
      case "pagamento_invalido":
        return (
          {
            titulo: "Informe um título de até 80 caracteres.",
            data: "Escolha o dia do pagamento (não pode ser no futuro).",
            categoria: "Escolha uma categoria.",
            participante: "Escolha quem pagou.",
          }[erro.campo ?? ""] ?? "Informe um valor maior que zero, com centavos exatos."
        );
      case "sem_permissao":
        return "Você não tem permissão para isso neste grupo.";
      case "valor_excede_disponivel":
        return "O valor passa do que ainda falta da sua cota. Confira o disponível acima.";
      case "pagamento_nao_pendente":
        return "Este pagamento já foi decidido e não pode mais mudar.";
      case "pagamento_nao_encontrado":
        return "Não encontramos este pagamento.";
      case "convite_nao_pendente":
        return "Este convite não está mais pendente (foi revogado, aceito ou recusado).";
      case "participacao_ja_existe":
        return "Esta pessoa já participa desta vaquinha.";
      case "organizador_nao_aceita":
        return "O organizador não pode aceitar convite da própria vaquinha.";
      case "criador_ja_participa":
        return "Você já participa desta Vaquinha. Atualize a página.";
      case "nao_encontrada":
      case "convite_nao_encontrado":
        return "Não encontramos esta vaquinha ou convite.";
      case "grupo_invalido":
        return (
          {
            imagem: "A imagem deve ser PNG, JPEG ou WebP válida.",
            nome: "Informe um nome de até 80 caracteres.",
            descricao: "A descrição pode ter até 500 caracteres.",
            categoria: "Escolha uma categoria da lista.",
            valorprospectado: "O valor estimado deve ser maior que zero, com centavos exatos.",
            cotaporparticipante: "A cota deve ser maior que zero, com centavos exatos e de até R$ 10.000,00.",
            cota: "Informe a cota de quem entrar pelo link, maior que zero e com centavos exatos.",
            email: "Informe um e-mail válido.",
            observacao: "A observação pode ter até 500 caracteres.",
            decisao: "Escolha uma decisão.",
          }[erro.campo ?? ""] ?? "Confira os dados informados."
        );
      case "criador_nao_sai":
        return "O criador não pode sair do próprio grupo.";
      case "nao_e_membro":
        return "Esta pessoa já não faz parte do grupo.";
      case "tem_a_receber":
        return "Ainda há valor a receber. Faça o acerto antes de sair.";
      case "pendencia_aberta":
        return "Há uma pendência desta pessoa em aberto. O criador precisa resolvê-la antes de ela voltar.";
      case "pendencia_resolvida":
        return "Esta pendência já foi resolvida.";
      case "pendencia_nao_encontrada":
        return "Não encontramos esta pendência.";
      case "sem_participantes":
        return "Não há participantes ativos para receber a divisão.";
      case "sem_credores":
        return "Ninguém tem valor a receber, então não há de quem abater.";
      case "decisao_definitiva":
        return "A decisão sobre uma pendência é definitiva.";
      case "membro_saiu":
        return "Este lançamento envolve quem já saiu do grupo e não pode mais ser alterado.";
      case "link_invalido":
        return "Este link não vale mais: expirou, foi cancelado ou está incompleto.";
      case "ja_participa":
        return "Você já faz parte deste grupo.";
      case "requisicao_invalida":
        return "Sua página ficou desatualizada. Recarregue e tente de novo.";
    }
    if (erro.status === 429) return "Muitas tentativas. Aguarde um minuto e tente de novo.";
    if (erro.status === 401) return "Sua sessão terminou. Entre novamente.";
  }
  return "Não foi possível concluir agora. Tente de novo em instantes.";
}
