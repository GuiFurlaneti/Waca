import { useEffect, useRef, useState } from "react";
import { cadastrar, confirmarEmail, ErroDaApi, esqueciMinhaSenha, redefinirSenha, reenviarConfirmacao, situacaoDoLink, type SituacaoDoLink, type TipoDeChavePix } from "../api";
import { mascararCpf } from "../componentes/Cpf";
import { CampoDeSenha, REGRA_DA_SENHA, RequisitosDaSenha, senhaCumpreRequisitos } from "../componentes/Senha";
import { mensagemDe } from "../mensagens";
import { emailDoCadastro } from "./Entrada";

/**
 * Token do link aberto pelo e-mail. Fica só em memória: assim que é lido, sai do endereço (ver App.lerRota), não vai
 * para o histórico, nem para o localStorage, nem para o cabeçalho Referer (a API e o site usam no-referrer).
 */
const tokenDoLink = { valor: "", versao: 0 };

export function guardarTokenDoLink(token: string) {
  tokenDoLink.valor = token;
  tokenDoLink.versao += 1;
}

/** Muda a cada link aberto: usada como `key` para a tela recomeçar do zero quando outro link chega na mesma aba. */
export const versaoDoLink = () => tokenDoLink.versao;

const TIPOS_DE_CHAVE: [TipoDeChavePix, string][] = [
  ["email", "E-mail"],
  ["telefone", "Telefone"],
  ["cpf", "CPF"],
  ["cnpj", "CNPJ"],
  ["aleatoria", "Aleatória"],
];

/** Moldura comum às telas de conta: logo, cartão e o link de volta para a entrada. */
function Moldura({ titulo, children, voltar = true }: { titulo: string; children: React.ReactNode; voltar?: boolean }) {
  const titulo1 = useRef<HTMLHeadingElement>(null);
  // Ao trocar de tela (ou de estado), o foco vai para o título: leitores de tela anunciam onde a pessoa está.
  useEffect(() => titulo1.current?.focus(), [titulo]);
  return (
    <main className="pagina estreita entrada conta-publica">
      <img className="logo" src="/waca-horizontal-preta.svg" alt="Waca" />
      <section className="cartao-da-conta">
        <h1 ref={titulo1} tabIndex={-1}>
          {titulo}
        </h1>
        {children}
      </section>
      {voltar && (
        <a className="link-da-entrada" href="#/entrar">
          Voltar para entrar
        </a>
      )}
    </main>
  );
}

function Erro({ texto }: { texto: string | null }) {
  return texto ? (
    <p id="erro" className="erro" role="alert">
      {texto}
    </p>
  ) : null;
}

/** Texto do motivo devolvido pela API para um campo do cadastro ou para a senha nova. */
function mensagemDoMotivo(campo: string | null, motivo: string | null): string {
  if (campo === "senha" || campo === null)
    return (
      {
        tamanho: "A senha precisa ter de 8 a 128 caracteres.",
        maiuscula: "A senha precisa de ao menos uma letra maiúscula.",
        especial: "A senha precisa de ao menos um caractere especial (como ! @ # $).",
        comum: "Essa senha é muito comum e fácil de adivinhar. Escolha outra.",
        dados_pessoais: "A senha não pode conter seu CPF nem o início do seu e-mail.",
        igual_a_atual: "A nova senha precisa ser diferente da atual.",
        diferente: "A confirmação é diferente da senha.",
      }[motivo ?? ""] ?? REGRA_DA_SENHA
    );
  return (
    {
      nome: "Informe seu nome (de 2 a 120 caracteres).",
      email: "Informe um e-mail válido.",
      confirmacaoDaSenha: "A confirmação é diferente da senha.",
      cpf: "CPF inválido. Confira os números ou deixe em branco.",
      telefone: "Informe o telefone com DDD, como (11) 91234-5678, ou deixe em branco.",
      chavePix: "Chave PIX inválida para o tipo escolhido.",
    }[campo] ?? "Confira os dados informados."
  );
}

// ------------------------------------------------------------------ Tela 02

export function CriarConta() {
  const [nome, setNome] = useState("");
  const [email, setEmail] = useState("");
  const [senha, setSenha] = useState("");
  const [confirmacao, setConfirmacao] = useState("");
  const [cpf, setCpf] = useState("");
  const [telefone, setTelefone] = useState("");
  const [tipoPix, setTipoPix] = useState<TipoDeChavePix>("email");
  const [pix, setPix] = useState("");
  const [erro, setErro] = useState<{ campo: string | null; texto: string } | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (enviando) return;
    if (!senhaCumpreRequisitos(senha)) return setErro({ campo: "senha", texto: REGRA_DA_SENHA });
    if (senha !== confirmacao) return setErro({ campo: "confirmacaoDaSenha", texto: "A confirmação é diferente da senha." });
    setErro(null);
    setEnviando(true);
    try {
      await cadastrar({
        nome: nome.trim(),
        email: email.trim(),
        senha,
        confirmacaoDaSenha: confirmacao,
        ...(cpf.trim() ? { cpf: cpf.trim() } : {}),
        ...(telefone.trim() ? { telefone: telefone.trim() } : {}),
        ...(pix.trim() ? { tipoDaChavePix: tipoPix, chavePix: pix.trim() } : {}),
      });
      emailDoCadastro.valor = email.trim();
      // As senhas saem da memória da tela antes de mudar de rota.
      setSenha("");
      setConfirmacao("");
      window.location.hash = "#/confirme-seu-email";
    } catch (falha) {
      setErro(
        falha instanceof ErroDaApi && falha.codigo === "cadastro_invalido"
          ? { campo: falha.campo, texto: mensagemDoMotivo(falha.campo, falha.motivo) }
          : { campo: null, texto: mensagemDe(falha) },
      );
      setEnviando(false);
    }
  }

  const invalido = (campo: string) => (erro?.campo === campo ? true : undefined);
  const descrito = (campo: string, extra?: string) => [erro?.campo === campo ? "erro" : null, extra].filter(Boolean).join(" ") || undefined;

  return (
    <Moldura titulo="Criar conta">
      <form onSubmit={enviar} noValidate aria-busy={enviando}>
        <p className="apoio">Campos com * são obrigatórios. Os demais você também pode preencher depois, no seu perfil.</p>
        <label htmlFor="c-nome">Nome *</label>
        <input id="c-nome" autoComplete="name" maxLength={120} value={nome} onChange={(e) => setNome(e.target.value)} aria-invalid={invalido("nome")} aria-describedby={descrito("nome")} required />
        <label htmlFor="c-email">E-mail *</label>
        <input
          id="c-email"
          type="email"
          autoComplete="email"
          inputMode="email"
          autoCapitalize="none"
          spellCheck={false}
          maxLength={77}
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          aria-invalid={invalido("email")}
          aria-describedby={descrito("email")}
          required
        />
        <label htmlFor="c-senha">Senha *</label>
        <CampoDeSenha id="c-senha" valor={senha} aoMudar={setSenha} autoComplete="new-password" descritoPor={descrito("senha", "c-requisitos")} invalido={invalido("senha")} />
        <RequisitosDaSenha id="c-requisitos" senha={senha} />
        <label htmlFor="c-confirmacao">Confirme a senha *</label>
        <CampoDeSenha id="c-confirmacao" valor={confirmacao} aoMudar={setConfirmacao} autoComplete="new-password" descritoPor={descrito("confirmacaoDaSenha")} invalido={invalido("confirmacaoDaSenha")} />

        <fieldset className="opcionais">
          <legend>Opcional</legend>
          <label htmlFor="c-cpf">CPF</label>
          <input id="c-cpf" inputMode="numeric" placeholder="000.000.000-00" value={cpf} onChange={(e) => setCpf(mascararCpf(e.target.value))} aria-invalid={invalido("cpf")} aria-describedby={descrito("cpf")} />
          <label htmlFor="c-telefone">Telefone</label>
          <input id="c-telefone" type="tel" autoComplete="tel" placeholder="(11) 91234-5678" value={telefone} onChange={(e) => setTelefone(e.target.value)} aria-invalid={invalido("telefone")} aria-describedby={descrito("telefone")} />
          <label htmlFor="c-tipo-pix">Tipo da chave PIX</label>
          <select id="c-tipo-pix" value={tipoPix} onChange={(e) => setTipoPix(e.target.value as TipoDeChavePix)}>
            {TIPOS_DE_CHAVE.map(([valor, rotulo]) => (
              <option key={valor} value={valor}>
                {rotulo}
              </option>
            ))}
          </select>
          <label htmlFor="c-pix">Chave PIX</label>
          <input id="c-pix" autoCapitalize="none" spellCheck={false} maxLength={140} value={pix} onChange={(e) => setPix(e.target.value)} aria-invalid={invalido("chavePix")} aria-describedby={descrito("chavePix")} />
        </fieldset>

        <Erro texto={erro?.texto ?? null} />
        <button className="principal" disabled={enviando || !nome.trim() || !email.trim() || !senha || !confirmacao}>
          {enviando ? "Criando…" : "Criar minha conta"}
        </button>
        <p className="criar-conta-chamada">
          Já tem conta? <a href="#/entrar">Entrar</a>
        </p>
      </form>
    </Moldura>
  );
}

// ------------------------------------------------------------------ Tela 03

/** Espera mínima entre reenvios, igual à da API. */
const INTERVALO_DE_REENVIO = 60;

export function ConfirmeSeuEmail() {
  const email = emailDoCadastro.valor;
  const [restante, setRestante] = useState(email ? INTERVALO_DE_REENVIO : 0);
  const [aviso, setAviso] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [informado, setInformado] = useState(email);

  useEffect(() => {
    if (restante <= 0) return;
    const t = setTimeout(() => setRestante((r) => r - 1), 1000);
    return () => clearTimeout(t);
  }, [restante]);

  async function reenviar() {
    if (enviando || restante > 0) return;
    setErro(null);
    setAviso(null);
    setEnviando(true);
    try {
      await reenviarConfirmacao(informado.trim());
      setAviso("Se houver um cadastro aguardando confirmação, enviamos um novo link. O anterior deixou de valer.");
      setRestante(INTERVALO_DE_REENVIO);
    } catch (falha) {
      setErro(mensagemDe(falha));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Moldura titulo="Só falta confirmar seu e-mail">
      <p>Enviamos um link para você concluir seu cadastro.</p>
      {email && (
        <p className="apoio">
          Confira a caixa de entrada de <strong>{email}</strong>.
        </p>
      )}
      <p className="apoio">Não encontrou? Veja também as pastas de spam e de promoções. O link vale por 24 horas.</p>
      {!email && (
        <>
          <label htmlFor="r-email">E-mail do cadastro</label>
          <input id="r-email" type="email" autoComplete="email" inputMode="email" autoCapitalize="none" spellCheck={false} maxLength={77} value={informado} onChange={(e) => setInformado(e.target.value)} />
        </>
      )}
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <Erro texto={erro} />
      <button type="button" className="secundario largo" onClick={() => void reenviar()} disabled={enviando || restante > 0 || !informado.trim()} aria-describedby="r-espera">
        {enviando ? "Reenviando…" : "Reenviar e-mail"}
      </button>
      <p id="r-espera" className="apoio pequena" aria-live="polite">
        {restante > 0 ? `Você poderá pedir outro e-mail em ${restante} s.` : " "}
      </p>
    </Moldura>
  );
}

// ------------------------------------------------------------------ Tela 04

type EstadoDoLink = "verificando" | SituacaoDoLink | "processando" | "concluido" | "falha";

/** Lê a situação do link sem usá-lo. Abrir a página nunca confirma nada. */
function useSituacaoDoLink(finalidade: "confirmacao" | "redefinicao"): [EstadoDoLink, (e: EstadoDoLink) => void] {
  const [estado, setEstado] = useState<EstadoDoLink>(tokenDoLink.valor ? "verificando" : "invalido");
  useEffect(() => {
    if (!tokenDoLink.valor) return;
    let atual = true;
    situacaoDoLink(tokenDoLink.valor, finalidade)
      .then((s) => atual && setEstado(s))
      .catch(() => atual && setEstado("falha"));
    return () => {
      atual = false;
    };
  }, [finalidade]);
  return [estado, setEstado];
}

export function ConfirmarEmail() {
  const [estado, setEstado] = useSituacaoDoLink("confirmacao");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);

  async function confirmar(e: React.FormEvent) {
    e.preventDefault();
    if (estado === "processando") return;
    setErro(null);
    setEstado("processando");
    try {
      await confirmarEmail(tokenDoLink.valor, senha);
      tokenDoLink.valor = "";
      setSenha("");
      setEstado("concluido");
    } catch (falha) {
      const codigo = falha instanceof ErroDaApi ? falha.codigo : null;
      if (codigo === "link_expirado") return setEstado("expirado");
      if (codigo === "link_invalido") return setEstado("invalido");
      setEstado("valido");
      setErro(codigo === "senha_incorreta" ? "A senha não confere com a do cadastro. Confira e tente de novo." : mensagemDe(falha));
    }
  }

  if (estado === "verificando")
    return (
      <Moldura titulo="Confirmar e-mail" voltar={false}>
        <p className="apoio" aria-busy="true">
          Conferindo o link…
        </p>
      </Moldura>
    );
  if (estado === "concluido")
    return (
      <Moldura titulo="E-mail confirmado!" voltar={false}>
        <p>Tudo certo. Agora é só entrar no Waca com seu e-mail e sua senha.</p>
        <a className="principal botao" href="#/entrar">
          Entrar no Waca
        </a>
      </Moldura>
    );
  if (estado === "expirado")
    return (
      <Moldura titulo="Este link expirou">
        <p>Por segurança, o link de confirmação vale por tempo limitado.</p>
        <a className="principal botao" href="#/confirme-seu-email">
          Pedir um novo link
        </a>
      </Moldura>
    );
  if (estado === "invalido")
    return (
      <Moldura titulo="Link inválido">
        <p>Este link não vale mais: já foi usado, foi substituído por outro mais novo ou está incompleto.</p>
        <p className="apoio">Se você já confirmou, é só entrar. Se não, abra o link do e-mail mais recente ou peça um novo.</p>
        <a className="principal botao" href="#/confirme-seu-email">
          Pedir um novo link
        </a>
      </Moldura>
    );
  if (estado === "falha")
    return (
      <Moldura titulo="Não foi possível conferir o link">
        <p>Houve uma falha temporária. Confira a internet e abra o link do e-mail de novo em instantes.</p>
      </Moldura>
    );
  return (
    <Moldura titulo="Confirmar e-mail">
      <form onSubmit={confirmar} noValidate aria-busy={estado === "processando"}>
        <p>Para concluir, digite a senha que você criou no cadastro. Isso garante que foi você quem pediu a conta.</p>
        <label htmlFor="ce-senha">Senha</label>
        <CampoDeSenha id="ce-senha" valor={senha} aoMudar={setSenha} autoComplete="current-password" descritoPor={erro ? "erro" : undefined} invalido={!!erro} />
        <Erro texto={erro} />
        <button className="principal" disabled={estado === "processando" || !senha}>
          {estado === "processando" ? "Confirmando…" : "Confirmar meu e-mail"}
        </button>
      </form>
    </Moldura>
  );
}

// ------------------------------------------------------------------ Tela 05

export function RecuperarAcesso() {
  const [email, setEmail] = useState("");
  const [enviado, setEnviado] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (enviando) return;
    setErro(null);
    setEnviando(true);
    try {
      await esqueciMinhaSenha(email.trim());
      setEnviado(true);
    } catch (falha) {
      setErro(mensagemDe(falha));
    } finally {
      setEnviando(false);
    }
  }

  if (enviado)
    return (
      <Moldura titulo="Vamos recuperar seu acesso">
        <p role="status">Se encontrarmos uma conta com esses dados, enviaremos as instruções para recuperar seu acesso.</p>
        <p className="apoio">O link vale por 30 minutos. Veja também as pastas de spam e de promoções.</p>
        <p className="apoio">
          Sua conta é antiga e entra pelo CPF, sem e-mail cadastrado? Fale com quem administra o Waca para redefinir a senha.
        </p>
      </Moldura>
    );
  return (
    <Moldura titulo="Vamos recuperar seu acesso">
      <form onSubmit={enviar} noValidate aria-busy={enviando}>
        <p className="apoio">Informe o e-mail da sua conta. Enviaremos um link para você criar uma nova senha.</p>
        <label htmlFor="rec-email">E-mail</label>
        <input
          id="rec-email"
          type="email"
          autoComplete="email"
          inputMode="email"
          autoCapitalize="none"
          spellCheck={false}
          maxLength={77}
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          aria-invalid={erro ? true : undefined}
          aria-describedby={erro ? "erro" : undefined}
          required
        />
        <Erro texto={erro} />
        <button className="principal" disabled={enviando || !email.trim()}>
          {enviando ? "Enviando…" : "Enviar instruções"}
        </button>
      </form>
    </Moldura>
  );
}

// ------------------------------------------------------------ Telas 06 e 07

export function RedefinirSenha() {
  const [estado, setEstado] = useSituacaoDoLink("redefinicao");
  const [senha, setSenha] = useState("");
  const [confirmacao, setConfirmacao] = useState("");
  const [erro, setErro] = useState<string | null>(null);

  async function salvar(e: React.FormEvent) {
    e.preventDefault();
    if (estado === "processando") return;
    if (!senhaCumpreRequisitos(senha)) return setErro(REGRA_DA_SENHA);
    if (senha !== confirmacao) return setErro("A confirmação é diferente da nova senha.");
    setErro(null);
    setEstado("processando");
    try {
      await redefinirSenha(tokenDoLink.valor, senha, confirmacao);
      tokenDoLink.valor = "";
      setSenha("");
      setConfirmacao("");
      setEstado("concluido");
    } catch (falha) {
      const codigo = falha instanceof ErroDaApi ? falha.codigo : null;
      if (codigo === "link_expirado") return setEstado("expirado");
      if (codigo === "link_invalido") return setEstado("invalido");
      setEstado("valido");
      setErro(codigo === "senha_recusada" && falha instanceof ErroDaApi ? mensagemDoMotivo(null, falha.motivo) : mensagemDe(falha));
    }
  }

  if (estado === "verificando")
    return (
      <Moldura titulo="Redefinir senha" voltar={false}>
        <p className="apoio" aria-busy="true">
          Conferindo o link…
        </p>
      </Moldura>
    );
  if (estado === "concluido")
    return (
      <Moldura titulo="Senha atualizada!" voltar={false}>
        <img className="ilustracao-da-conta" src="/ilustracoes/SUCCESS-03-compromisso-quitado-mobile.webp" alt="" />
        <p>Agora você já pode entrar no Waca com sua nova senha.</p>
        <p className="apoio">Por segurança, encerramos as sessões abertas em outros aparelhos.</p>
        <a className="principal botao" href="#/entrar">
          Entrar no Waca
        </a>
      </Moldura>
    );
  if (estado === "expirado" || estado === "invalido" || estado === "falha")
    return (
      <Moldura titulo={estado === "expirado" ? "Este link expirou" : estado === "falha" ? "Não foi possível conferir o link" : "Link inválido"}>
        <p>
          {estado === "expirado"
            ? "Por segurança, o link de redefinição vale por 30 minutos."
            : estado === "falha"
              ? "Houve uma falha temporária. Confira a internet e abra o link do e-mail de novo em instantes."
              : "Este link não vale mais: já foi usado, foi substituído por outro mais novo ou está incompleto."}
        </p>
        {estado !== "falha" && (
          <a className="principal botao" href="#/esqueci-minha-senha">
            Pedir um novo link
          </a>
        )}
      </Moldura>
    );
  return (
    <Moldura titulo="Redefinir senha">
      <form onSubmit={salvar} noValidate aria-busy={estado === "processando"}>
        <label htmlFor="rs-nova">Nova senha</label>
        <CampoDeSenha id="rs-nova" valor={senha} aoMudar={setSenha} autoComplete="new-password" descritoPor={["rs-requisitos", erro ? "erro" : ""].filter(Boolean).join(" ")} invalido={!!erro} />
        <RequisitosDaSenha id="rs-requisitos" senha={senha} />
        <label htmlFor="rs-confirmacao">Confirme a nova senha</label>
        <CampoDeSenha id="rs-confirmacao" valor={confirmacao} aoMudar={setConfirmacao} autoComplete="new-password" invalido={!!erro && senha !== confirmacao} />
        <Erro texto={erro} />
        <button className="principal" disabled={estado === "processando" || !senha || !confirmacao}>
          {estado === "processando" ? "Salvando…" : "Salvar nova senha"}
        </button>
      </form>
    </Moldura>
  );
}
