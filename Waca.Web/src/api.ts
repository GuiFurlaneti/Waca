// Cliente da API do Waca. Identidade só pela sessão (cookie HttpOnly); CSRF pelo cabeçalho X-XSRF-TOKEN.

export interface Vaquinha {
  id: string;
  nome: string;
  criadaEm: string;
}

export class ErroDaApi extends Error {
  constructor(
    public status: number,
    public codigo: string | null,
    public campo: string | null = null,
    public motivo: string | null = null,
  ) {
    super(codigo ?? `HTTP ${status}`);
  }
}

const BASE = "/api";
export const EVENTO_SESSAO_EXPIRADA = "waca:sessao-expirada";

function lerCookie(nome: string): string | null {
  const par = document.cookie.split("; ").find((c) => c.startsWith(nome + "="));
  return par ? decodeURIComponent(par.slice(nome.length + 1)) : null;
}

async function garantirCsrf(renovar = false): Promise<string> {
  let token = lerCookie("XSRF-TOKEN");
  if (!token || renovar) {
    await fetch(`${BASE}/autenticacao/antiforgery`, { credentials: "same-origin" });
    token = lerCookie("XSRF-TOKEN");
  }
  if (!token) throw new ErroDaApi(0, "csrf_indisponivel");
  return token;
}

async function lerErro(resposta: Response): Promise<ErroDaApi> {
  let codigo: string | null = null;
  let campo: string | null = null;
  let motivo: string | null = null;
  try {
    const corpo = (await resposta.json()) as { erro?: string; campo?: string; motivo?: string };
    codigo = corpo.erro ?? null;
    campo = corpo.campo ?? null;
    motivo = corpo.motivo ?? null;
  } catch {
    /* corpo vazio ou não JSON */
  }
  // 401 em uma ação autenticada: a sessão terminou (expirou ou foi revogada). A aplicação volta para a entrada.
  if (resposta.status === 401) window.dispatchEvent(new Event(EVENTO_SESSAO_EXPIRADA));
  return new ErroDaApi(resposta.status, codigo, campo, motivo);
}

/**
 * Repete envios que podem ser feitos duas vezes sem efeito duplicado quando a falha é passageira: rede, demora ou erro
 * do servidor (por exemplo, o primeiro acesso depois de um tempo parado). Recusas da API não são repetidas.
 */
async function repetirSeFalhar<T>(acao: () => Promise<T>): Promise<T> {
  for (let tentativa = 1; ; tentativa++) {
    try {
      return await acao();
    } catch (falha) {
      if (tentativa === 3 || (falha instanceof ErroDaApi && falha.status < 500)) throw falha;
      await new Promise((r) => setTimeout(r, tentativa * 1500));
    }
  }
}

/** Limite de espera dos envios de imagem. */
const ESPERA_DA_IMAGEM = 60_000;

async function enviar(caminho: string, corpo: unknown, cabecalhos: Record<string, string> = {}, esperaMaxima?: number): Promise<Response> {
  const postar = (token: string) =>
    fetch(`${BASE}${caminho}`, {
      method: "POST",
      credentials: "same-origin",
      headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": token, ...cabecalhos },
      body: JSON.stringify(corpo),
      signal: esperaMaxima ? AbortSignal.timeout(esperaMaxima) : undefined,
    });
  let resposta = await postar(await garantirCsrf());
  if (!resposta.ok) {
    let erro = await lerErro(resposta);
    // O token guardado pode ser de uma sessão que já terminou. A recusa acontece antes de qualquer processamento,
    // então é seguro obter um token novo e repetir uma única vez.
    if (erro.codigo !== "requisicao_invalida") throw erro;
    resposta = await postar(await garantirCsrf(true));
    if (!resposta.ok) throw await lerErro(resposta);
  }
  return resposta;
}

/** Quem está autenticado, ou null se não houver sessão. */
export async function eu(): Promise<{ pessoaId: string; email: string; administrador: boolean; trocarSenha: boolean } | null> {
  const resposta = await fetch(`${BASE}/autenticacao/eu`, { credentials: "same-origin" });
  if (resposta.status === 401) return null;
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta.json();
}

/** `identificador`: e-mail, CPF ou o login do administrador inicial. */
export async function entrar(identificador: string, senha: string, manterConectado: boolean, aparelho: boolean): Promise<void> {
  await enviar("/autenticacao/entrar", { identificador, senha, manterConectado, aparelho });
}

/** Quais fluxos públicos de conta estão ligados neste ambiente. */
export interface RecursosDeConta {
  cadastroPublico: boolean;
  recuperacaoDeSenha: boolean;
}

export async function recursosDeConta(): Promise<RecursosDeConta> {
  try {
    const resposta = await fetch(`${BASE}/autenticacao/recursos`, { credentials: "same-origin" });
    if (resposta.ok) return await resposta.json();
  } catch {
    /* sem resposta: os fluxos ficam escondidos */
  }
  return { cadastroPublico: false, recuperacaoDeSenha: false };
}

export interface NovoCadastro {
  nome: string;
  email: string;
  senha: string;
  confirmacaoDaSenha: string;
  cpf?: string;
  telefone?: string;
  tipoDaChavePix?: string;
  chavePix?: string;
}

/** Sempre 202 quando os dados são válidos, exista ou não conta com o e-mail. */
export async function cadastrar(dados: NovoCadastro): Promise<void> {
  await enviar("/autenticacao/cadastro", dados);
}

export async function reenviarConfirmacao(email: string): Promise<void> {
  await enviar("/autenticacao/confirmacao/reenviar", { email });
}

export type SituacaoDoLink = "valido" | "expirado" | "invalido";

/** Consulta o link sem usá-lo. */
export async function situacaoDoLink(token: string, finalidade: "confirmacao" | "redefinicao"): Promise<SituacaoDoLink> {
  const resposta = await enviar("/autenticacao/link", { token, finalidade });
  return ((await resposta.json()) as { situacao: SituacaoDoLink }).situacao;
}

export async function confirmarEmail(token: string, senha: string): Promise<void> {
  await enviar("/autenticacao/confirmacao", { token, senha });
}

export async function esqueciMinhaSenha(email: string): Promise<void> {
  await enviar("/autenticacao/senha/esqueci", { email });
}

export async function redefinirSenha(token: string, novaSenha: string, confirmacaoDaSenha: string): Promise<void> {
  await enviar("/autenticacao/senha/redefinir", { token, novaSenha, confirmacaoDaSenha });
}

/** Conta antiga (CPF) associa um e-mail ao acesso; o link vai para o novo endereço. */
export async function associarEmail(email: string, senhaAtual: string): Promise<void> {
  await enviar("/autenticacao/email", { email, senhaAtual });
}

/** Só administradores; a API confere a permissão. */
export async function criarUsuario(usuario: { nome: string; cpf: string; senha: string }): Promise<void> {
  await enviar("/admin/usuarios", usuario);
}

export interface UsuarioDaLista {
  id: string;
  nome: string | null;
  cpfMascarado: string;
  papel: string;
}

export interface UsuarioAdministrado {
  id: string;
  nome: string | null;
  apelido: string | null;
  cpf: string | null;
  emailDaConta: string | null;
  emailDeContato: string | null;
  telefone: string | null;
  mostrarTelefone: boolean;
  temFoto: boolean;
  papel: string;
  chavesPix: { id: string; tipo: string; valor: string }[];
}

export type EdicaoDeUsuario = Partial<{ nome: string; apelido: string; cpf: string; telefone: string; email: string; mostrarTelefone: boolean }>;

const doUsuario = (id: string) => `/admin/usuarios/${encodeURIComponent(id)}`;

export const listarUsuarios = (busca: string, pagina: number, tamanho: number) =>
  buscar<Pagina<UsuarioDaLista>>(`/admin/usuarios${consulta({ busca, pagina, tamanho })}`);

export const obterUsuario = (id: string) => buscar<UsuarioAdministrado>(doUsuario(id));

export async function editarUsuario(id: string, alteracao: EdicaoDeUsuario): Promise<void> {
  await enviar(doUsuario(id), alteracao);
}

export async function redefinirSenhaDoUsuario(id: string, novaSenha: string): Promise<void> {
  await enviar(`${doUsuario(id)}/senha`, { novaSenha });
}

export async function adicionarChavePixDoUsuario(id: string, tipo: string, valor: string): Promise<void> {
  await enviar(`${doUsuario(id)}/chaves-pix`, { tipo, valor });
}

export async function removerChavePixDoUsuario(id: string, chaveId: string): Promise<void> {
  await enviar(`${doUsuario(id)}/chaves-pix/${encodeURIComponent(chaveId)}/remover`, {});
}

export const urlDaFotoDoUsuario = (id: string, versao: number) => `${BASE}${doUsuario(id)}/foto?v=${versao}`;

export async function definirFotoDoUsuario(id: string, conteudoBase64: string | null): Promise<void> {
  await (conteudoBase64 === null ? enviar(`${doUsuario(id)}/foto/remover`, {}) : enviar(`${doUsuario(id)}/foto`, { conteudo: conteudoBase64 }));
}

export async function trocarSenha(senhaAtual: string, novaSenha: string): Promise<void> {
  await enviar("/autenticacao/senha", { senhaAtual, novaSenha });
}

export async function sair(): Promise<void> {
  await enviar("/autenticacao/sair", {});
}

export async function listarVaquinhas(): Promise<Vaquinha[]> {
  const resposta = await fetch(`${BASE}/vaquinhas`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return ((await resposta.json()) as { itens: Vaquinha[] }).itens;
}

/** `chave` identifica a tentativa: reenviar com a mesma chave não cria outra vaquinha. */
export async function criarVaquinha(
  nome: string,
  somenteCriadorRegistra: boolean,
  chave: string,
  valores: { valorProspectado: string; cotaPorParticipante: string; minhaCota: string; categoria: string; exibirFaltantes: boolean },
): Promise<Vaquinha> {
  const resposta = await enviar("/vaquinhas", { nome, somenteCriadorRegistra, ...valores }, { "Idempotency-Key": chave });
  return resposta.json();
}

/** O organizador que ainda não participa passa a participar com esta cota. */
export async function entrarComMinhaCota(vaquinhaId: string, cota: string): Promise<void> {
  await enviar(`/vaquinhas/${encodeURIComponent(vaquinhaId)}/minha-cota`, { cota });
}

/** Detalhe de uma vaquinha do organizador; null se não existir ou não for dele (a API não distingue). */
export async function obterVaquinha(id: string): Promise<Vaquinha | null> {
  const resposta = await fetch(`${BASE}/vaquinhas/${encodeURIComponent(id)}`, { credentials: "same-origin" });
  if (resposta.status === 404) return null;
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta.json();
}

export type EstadoDoConvite = "pendente" | "expirado" | "revogado" | "aceito" | "recusado";

export interface Convite {
  id: string;
  nome: string;
  email: string;
  /** Texto decimal com ponto, por exemplo "120.00". */
  cota: string;
  estado: EstadoDoConvite;
  criadoEm: string;
  expiraEm: string;
}

export async function listarConvites(vaquinhaId: string): Promise<Convite[]> {
  const resposta = await fetch(`${BASE}/vaquinhas/${encodeURIComponent(vaquinhaId)}/convites`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return ((await resposta.json()) as { itens: Convite[] }).itens;
}

export async function emitirConvite(vaquinhaId: string, pedido: { nome: string; email: string; cota: string }): Promise<Convite> {
  const resposta = await enviar(`/vaquinhas/${encodeURIComponent(vaquinhaId)}/convites`, pedido);
  return resposta.json();
}

export async function revogarConvite(vaquinhaId: string, conviteId: string): Promise<void> {
  await enviar(`/vaquinhas/${encodeURIComponent(vaquinhaId)}/convites/${encodeURIComponent(conviteId)}/revogar`, {});
}

/** Encerra todas as sessões da conta, inclusive a atual. */
export async function sairDeTodos(): Promise<void> {
  await enviar("/autenticacao/sair-todos", {});
}

/** Convite pendente visto pelo convidado: só o nome da vaquinha, a cota proposta e a validade. */
export interface ConviteRecebido {
  id: string;
  nomeDaVaquinha: string;
  cota: string;
  expiraEm: string;
}

/** Participação vista pela própria pessoa: só a própria cota. */
export interface MinhaParticipacao {
  vaquinhaId: string;
  nomeDaVaquinha: string;
  cota: string;
  ativadaEm: string;
}

export interface Participante {
  id: string;
  nome: string;
  email: string;
  cota: string;
  ativadoEm: string;
  administrador: boolean;
}

export async function listarConvitesRecebidos(): Promise<ConviteRecebido[]> {
  const resposta = await fetch(`${BASE}/convites/recebidos`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return ((await resposta.json()) as { itens: ConviteRecebido[] }).itens;
}

export async function aceitarConvite(id: string): Promise<MinhaParticipacao> {
  const resposta = await enviar(`/convites/${encodeURIComponent(id)}/aceitar`, {});
  return resposta.json();
}

export async function recusarConvite(id: string): Promise<void> {
  await enviar(`/convites/${encodeURIComponent(id)}/recusar`, {});
}

export async function listarMinhasParticipacoes(): Promise<MinhaParticipacao[]> {
  const resposta = await fetch(`${BASE}/participacoes/minhas`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return ((await resposta.json()) as { itens: MinhaParticipacao[] }).itens;
}

/** Só o organizador: participantes ativos e o total combinado (soma das cotas ativas). */
export async function listarParticipantes(vaquinhaId: string): Promise<{ itens: Participante[]; totalCombinado: string }> {
  const resposta = await fetch(`${BASE}/vaquinhas/${encodeURIComponent(vaquinhaId)}/participantes`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta.json();
}

/** Visão do participante (DEC-018): a própria cota, o total do grupo e só os nomes de quem participa. */
export interface VisaoDoParticipante {
  vaquinhaId: string;
  nomeDaVaquinha: string;
  minhaCota: string;
  ativadaEm: string;
  totalCombinado: string;
  participantes: string[];
  /** Soma dos próprios pagamentos confirmados. */
  meuPago: string;
}

/** null se a pessoa não participa dessa vaquinha (a API não distingue de inexistente). */
export async function obterParticipacao(vaquinhaId: string): Promise<VisaoDoParticipante | null> {
  const resposta = await fetch(`${BASE}/participacoes/${encodeURIComponent(vaquinhaId)}`, { credentials: "same-origin" });
  if (resposta.status === 404) return null;
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta.json();
}

export interface RegistroDePagamento {
  id: string;
  participacaoId: string;
  participante: string;
  valor: string;
  titulo: string;
  /** Dia da despesa ("AAAA-MM-DD"), diferente de quando foi registrada. */
  data: string;
  categoria: string;
  registradoPor: string;
  registradoEm: string;
  excluidoEm: string | null;
  corrigido: boolean;
  efetivadoPelaRegra: boolean;
  possoAlterar: boolean;
  /** Valores que o lançamento teve antes das correções, do original ao mais recente. */
  versoesAnteriores: { valor: string; titulo: string; data: string; categoria: string; registradoPor: string; registradoEm: string }[];
  /** Excluído porque uma correção entrou no lugar. */
  substituido: boolean;
}

export interface VisaoDosRegistros {
  souCriador: boolean;
  somenteCriadorRegistra: boolean;
  podeRegistrarPara: { participacaoId: string; nome: string; disponivel: string }[];
  /** Nula para o criador que ainda não definiu a própria cota. */
  minhaParticipacaoId: string | null;
  /** Categoria da Waquinha; nula nas antigas em que ninguém escolheu uma. */
  categoria: string | null;
  itens: RegistroDePagamento[];
  pagina: number;
  tamanho: number;
  total: number;
  totalDePaginas: number;
}

export interface NovoPagamento {
  participacaoId: string;
  titulo: string;
  valor: string;
  data: string;
}

const registrosDe = (vaquinhaId: string) => `/waquinhas/${encodeURIComponent(vaquinhaId)}/pagamentos`;

export const listarRegistros = (vaquinhaId: string, filtro: { busca?: string; categoria?: string; pagina?: number; tamanho?: number } = {}) =>
  buscar<VisaoDosRegistros>(`${registrosDe(vaquinhaId)}${consulta(filtro)}`);

export async function registrarPagamento(vaquinhaId: string, pagamento: NovoPagamento, chave: string): Promise<void> {
  await enviar(registrosDe(vaquinhaId), pagamento, { "Idempotency-Key": chave });
}

export async function editarRegistro(vaquinhaId: string, id: string, pagamento: NovoPagamento): Promise<void> {
  await enviar(`${registrosDe(vaquinhaId)}/${encodeURIComponent(id)}/editar`, pagamento);
}

export async function excluirRegistro(vaquinhaId: string, id: string): Promise<void> {
  await enviar(`${registrosDe(vaquinhaId)}/${encodeURIComponent(id)}/excluir`, {});
}

export type TipoDeEvento =
  | "conviteEmitido"
  | "conviteAceito"
  | "conviteRecusado"
  | "conviteRevogado"
  | "participacaoAtivada"
  | "pagamentoDeclarado"
  | "pagamentoConfirmado"
  | "pagamentoRecusado"
  | "cotaAlterada"
  | "pagamentoRegistrado"
  | "pagamentoExcluido"
  | "saidaVoluntaria"
  | "membroRemovido"
  | "pendenciaIgnorada"
  | "pendenciaRedistribuida";

export interface EventoDoHistorico {
  tipo: TipoDeEvento;
  quando: string;
  participante: string;
  /** Cota ou valor do pagamento, como texto decimal. */
  valor: string | null;
  motivo: string | null;
  /** Só na alteração de cota: o valor anterior (o novo vem em `valor`). */
  valorAnterior: string | null;
}

/** Histórico completo da vaquinha, só para o organizador. */
export const obterHistoricoDaVaquinha = (vaquinhaId: string, pagina = 1) =>
  buscar<Pagina<EventoDoHistorico>>(`/vaquinhas/${encodeURIComponent(vaquinhaId)}/historico${consulta({ pagina })}`);

/** Histórico da própria participação (só os próprios fatos). */
export const obterMeuHistorico = (vaquinhaId: string, pagina = 1) =>
  buscar<Pagina<EventoDoHistorico>>(`/participacoes/${encodeURIComponent(vaquinhaId)}/historico${consulta({ pagina })}`);

export interface CotaAlterada {
  alterada: boolean;
  cotaAnterior: string;
  cota: string;
}

/** Só o organizador. Um valor igual ao atual não gera alteração (`alterada: false`). */
export async function alterarCota(vaquinhaId: string, participacaoId: string, cota: string): Promise<CotaAlterada> {
  const resposta = await enviar(
    `/vaquinhas/${encodeURIComponent(vaquinhaId)}/participantes/${encodeURIComponent(participacaoId)}/cota`,
    { cota },
  );
  return resposta.json();
}

export type TipoDeChavePix = "cpf" | "cnpj" | "email" | "telefone" | "aleatoria";

export interface ChavePix {
  id: string;
  tipo: TipoDeChavePix;
  valor: string;
}

/** Perfil da própria pessoa. O CPF vem sempre mascarado. */
export interface Perfil {
  email: string;
  nome: string | null;
  /** Como a pessoa é chamada nas telas; vazio vale o nome completo. */
  apelido: string | null;
  telefone: string | null;
  cpfMascarado: string | null;
  temFoto: boolean;
  chavesPix: ChavePix[];
  mostrarTelefone: boolean;
  emailEditavel: boolean;
  cpfDeAcesso: boolean;
  /** Nulo enquanto a pessoa nunca escolheu. */
  tema: EscolhaDeTema | null;
  /** Nulo enquanto a primeira experiência não começou. */
  primeiroAcesso: EstadoDoPrimeiroAcesso | null;
}

export interface Aviso {
  id: string;
  modo: "acertos" | "waquinha" | "rats";
  categoria: "lembretes" | "grupos" | "pagamentos" | "conquistas";
  titulo: string;
  descricao: string;
  destino: string;
  criadoEm: string;
  lido: boolean;
  situacao: string | null;
}

export interface CentralDeAvisos {
  itens: Aviso[];
  naoLidas: number;
}

export type TipoDeAviso = "antes" | "no_dia" | "depois" | "grupos" | "pagamentos" | "conquistas";

export const obterAvisos = () => buscar<CentralDeAvisos>("/notificacoes");

export async function marcarAvisoLido(id?: string): Promise<void> {
  await enviar(id ? `/notificacoes/${encodeURIComponent(id)}/lida` : "/notificacoes/lidas", {});
}

export const obterPreferenciasDeAvisos = async () => (await buscar<{ desligadas: TipoDeAviso[] }>("/notificacoes/preferencias")).desligadas;

export async function salvarPreferenciasDeAvisos(desligadas: TipoDeAviso[]): Promise<void> {
  await enviar("/notificacoes/preferencias", { desligadas });
}

export type EstadoDoPrimeiroAcesso = "em_andamento" | "concluido" | "ignorado";

export async function salvarPrimeiroAcesso(estado: EstadoDoPrimeiroAcesso): Promise<void> {
  await enviar("/perfil/primeiro-acesso", { estado });
}

export async function salvarTema(tema: EscolhaDeTema): Promise<void> {
  await enviar("/perfil/tema", { tema });
}

export async function obterPerfil(): Promise<Perfil> {
  const resposta = await fetch(`${BASE}/perfil`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta.json();
}

/** Avisa o cabeçalho de que nome, apelido ou foto mudaram. */
export const EVENTO_PERFIL_ALTERADO = "waca:perfil-alterado";
const perfilAlterado = () => window.dispatchEvent(new Event(EVENTO_PERFIL_ALTERADO));

/** Campo ausente mantém o valor; texto vazio apaga. */
export async function salvarPerfil(alteracao: { nome?: string; apelido?: string; telefone?: string; cpf?: string; mostrarTelefone?: boolean; email?: string }): Promise<Perfil> {
  const resposta = await enviar("/perfil", alteracao);
  perfilAlterado();
  return resposta.json();
}

export async function adicionarChavePix(tipo: TipoDeChavePix, valor: string): Promise<ChavePix> {
  const resposta = await enviar("/perfil/chaves-pix", { tipo, valor });
  return resposta.json();
}

export async function removerChavePix(id: string): Promise<void> {
  await enviar(`/perfil/chaves-pix/${encodeURIComponent(id)}/remover`, {});
}

export async function enviarFoto(conteudoBase64: string): Promise<void> {
  await enviar("/perfil/foto", { conteudo: conteudoBase64 });
  perfilAlterado();
}

export async function removerFoto(): Promise<void> {
  await enviar("/perfil/foto/remover", {});
  perfilAlterado();
}

export const urlDaFoto = (versao: number) => `${BASE}/perfil/foto?v=${versao}`;

export type SituacaoDaWaquinha = "semParticipantes" | "emAndamento" | "quitada";

/** Totais são do grupo; `minhaCota` e `aPagar` são só da própria pessoa (nulos para o organizador). */
export interface CartaoDaWaquinha {
  id: string;
  nome: string;
  descricao: string | null;
  temImagem: boolean;
  souOrganizador: boolean;
  situacao: SituacaoDaWaquinha;
  arrecadado: string;
  totalCombinado: string;
  participantes: number;
  minhaCota: string | null;
  aPagar: string | null;
  criadaEm: string;
}

export interface Membro {
  pessoaId: string;
  nome: string;
  organizador: boolean;
  souEu: boolean;
  temFoto: boolean;
  chavesPix: { tipo: TipoDeChavePix; valor: string }[];
  /** Administradores recebem a de todos; cada participante, só a própria (DEC-018). */
  cota: { cota: string; pago: string; restante: string } | null;
  administrador: boolean;
  /** Só quando a Waquinha exibe os pagamentos faltantes para todos. */
  falta: string | null;
}

const grupo = (id: string) => `/waquinhas/${encodeURIComponent(id)}`;

async function buscar<T>(caminho: string): Promise<T> {
  const resposta = await fetch(`${BASE}${caminho}`, { credentials: "same-origin" });
  if (!resposta.ok) throw await lerErro(resposta);
  return resposta.json();
}

export const listarCartoes = async () => (await buscar<{ itens: CartaoDaWaquinha[] }>("/waquinhas")).itens;
export const listarMembros = async (id: string) => (await buscar<{ itens: Membro[] }>(`${grupo(id)}/membros`)).itens;
export const obterDetalhes = (id: string) => buscar<{ descricao: string | null; temImagem: boolean }>(`${grupo(id)}/detalhes`);

export async function definirDescricao(id: string, descricao: string): Promise<void> {
  await enviar(`${grupo(id)}/descricao`, { descricao });
}

export async function definirImagem(id: string, conteudo: string): Promise<void> {
  await repetirSeFalhar(() => enviar(`${grupo(id)}/imagem`, { conteudo, remover: false }, {}, ESPERA_DA_IMAGEM));
}

export async function removerImagem(id: string): Promise<void> {
  await enviar(`${grupo(id)}/imagem`, { remover: true });
}

export const urlDaImagem = (id: string, versao = 0) => `${BASE}${grupo(id)}/imagem?v=${versao}`;
export const urlDaFotoDoMembro = (id: string, pessoaId: string) => `${BASE}${grupo(id)}/membros/${encodeURIComponent(pessoaId)}/foto`;

export interface ResumoDeRats {
  id: string;
  nome: string;
  descricao: string | null;
  membros: number;
  meuSaldo: string;
  totalDeDespesas: string;
}

export interface MembroDoRats {
  pessoaId: string;
  nome: string;
  souEu: boolean;
  saldo: string;
  temFoto: boolean;
  chavesPix: { tipo: TipoDeChavePix; valor: string }[];
  administrador: boolean;
}

export interface OperacaoDoRats {
  id: string;
  tipo: "despesa" | "estorno" | "ajuste" | "acerto" | "perdao" | "rateio";
  autorId: string;
  criadaEm: string;
  descricao: string | null;
  valor: string;
  de: string | null;
  para: string | null;
  data: string | null;
  observacao: string | null;
  justificativa: string | null;
  estornaId: string | null;
  estornada: boolean;
  categoria: string | null;
  parcelas: { pessoaId: string; valor: string }[];
  lancamentos: { pessoaId: string; variacao: string; saldoAnterior: string; saldoDepois: string }[];
}

export interface VisaoDoRats {
  id: string;
  nome: string;
  descricao: string | null;
  membros: MembroDoRats[];
  sugestoes: { de: string; para: string; valor: string }[];
  souCriador: boolean;
  somenteCriadorRegistra: boolean;
  criadorId: string;
  /** Somas só das despesas que não foram canceladas. */
  totalDeDespesas: string;
  minhaParte: string;
  jaAdiantei: string;
  pagadores: string[];
}

export interface DespesaDoRats {
  descricao: string;
  valor: string;
  pagadorId: string;
  data: string | null;
  categoria: string;
  participantes: string[];
  observacao: string;
  justificativa?: string;
}

const rats = (id: string) => `/rats/${encodeURIComponent(id)}`;

export const listarRats = async () => (await buscar<{ itens: ResumoDeRats[] }>("/rats")).itens;
export const obterRats = (id: string) => buscar<VisaoDoRats>(rats(id));
export const listarConvitesDeRats = async () =>
  (await buscar<{ itens: { id: string; nomeDoRats: string }[] }>("/rats/convites")).itens;
export const urlDaFotoNoRats = (id: string, pessoaId: string) => `${BASE}${rats(id)}/membros/${encodeURIComponent(pessoaId)}/foto`;

export async function criarRats(nome: string, descricao: string, somenteCriadorRegistra: boolean): Promise<string> {
  const resposta = await enviar("/rats", { nome, descricao, somenteCriadorRegistra });
  return ((await resposta.json()) as { id: string }).id;
}

export async function responderConviteDeRats(id: string, aceitar: boolean): Promise<void> {
  await enviar(`/rats/convites/${encodeURIComponent(id)}/${aceitar ? "aceitar" : "recusar"}`, {});
}

export async function convidarParaRats(id: string, email: string): Promise<void> {
  await enviar(`${rats(id)}/convites`, { email });
}

export async function registrarDespesa(id: string, despesa: DespesaDoRats, chave: string): Promise<void> {
  await enviar(`${rats(id)}/despesas`, despesa, { "Idempotency-Key": chave });
}

export async function editarDespesa(id: string, despesaId: string, despesa: DespesaDoRats): Promise<void> {
  await enviar(`${rats(id)}/despesas/${encodeURIComponent(despesaId)}/editar`, despesa);
}

export async function estornarOperacao(id: string, operacaoId: string, justificativa: string): Promise<void> {
  await enviar(`${rats(id)}/operacoes/${encodeURIComponent(operacaoId)}/estornar`, { justificativa });
}

export interface GrupoNoPainel {
  id: string;
  nome: string;
  tipo: "waquinha" | "rats";
  saldo: string;
  gasto: string;
  souCriador: boolean;
}

/** Painel calculado pelo servidor. Valores em texto decimal; saldo positivo é a receber. */
export interface Painel {
  saldo: string;
  aReceber: string;
  aPagar: string;
  pago: string;
  categorias: { categoria: string; valor: string }[];
  grupos: GrupoNoPainel[];
  todosOsGrupos: GrupoNoPainel[];
  principaisGastos: { descricao: string; grupo: string; valor: string; data: string; categoria: string }[];
  movimentos: { quando: string; grupoId: string; grupo: string; descricao: string; efeito: string }[];
  evolucao: { data: string; saldo: string }[];
  origens: { origem: Origem; aReceber: string; aPagar: string }[];
  acertos: AcertosNoPainel;
}

export interface Vencimento {
  id: string;
  tipo: "pagar" | "receber";
  nome: string;
  descricao: string;
  data: string;
  /** O que falta da parcela. */
  valor: string;
  /** Presentes só quando o vencimento faz parte de um parcelamento. */
  parcela?: number | null;
  parcelas?: number | null;
}

/** Não depende do grupo escolhido. `vencimentos` traz até três parcelas vencidas ou que vencem até `ate`. */
export interface AcertosNoPainel {
  aReceber: string;
  aPagar: string;
  tem: boolean;
  hoje: string;
  ate: string;
  vencimentos: Vencimento[];
}

export type Origem = "waquinhas" | "rats" | "acertos";

export const obterPainel = (grupoId: string, origem = "") => buscar<Painel>(`/painel${consulta({ grupo: grupoId, origem })}`);

/** Monta a query string ignorando valores vazios. */
function consulta(parametros: Record<string, string | number | undefined>): string {
  const q = new URLSearchParams();
  for (const [nome, valor] of Object.entries(parametros)) if (valor !== undefined && valor !== "") q.set(nome, String(valor));
  const texto = q.toString();
  return texto ? `?${texto}` : "";
}

export interface Pagina<T> {
  itens: T[];
  pagina: number;
  tamanho: number;
  total: number;
  totalDePaginas: number;
}

export const listarOperacoes = (id: string, filtro: { busca?: string; pessoa?: string; de?: string; ate?: string; pagina?: number }) =>
  buscar<Pagina<OperacaoDoRats>>(`${rats(id)}/operacoes${consulta(filtro)}`);

export type TipoDeGrupo = "waquinha" | "rats";

/** Linha da lista única; valores que não se aplicam vêm nulos. */
export interface GrupoNaLista {
  tipo: TipoDeGrupo;
  id: string;
  nome: string;
  souCriador: boolean;
  temImagem: boolean;
  atualizadoEm: string;
  participantes: number;
  arrecadado: string | null;
  combinado: string | null;
  aPagar: string | null;
  saldo: string | null;
  despesas: string | null;
  pendencias: number;
}

export type Ordenacao = "recentes" | "antigos" | "az" | "za";

const ORDENS: Record<Ordenacao, { ordem: string; direcao: string }> = {
  recentes: { ordem: "atualizacao", direcao: "desc" },
  antigos: { ordem: "atualizacao", direcao: "asc" },
  az: { ordem: "nome", direcao: "asc" },
  za: { ordem: "nome", direcao: "desc" },
};

export const listarGrupos = (filtro: { busca: string; ordenacao: Ordenacao; pagina: number; tamanho: number; tipo?: "" | "waquinha" | "rats" }) =>
  buscar<Pagina<GrupoNaLista>>(`/grupos${consulta({ busca: filtro.busca, tipo: filtro.tipo, ...ORDENS[filtro.ordenacao], pagina: filtro.pagina, tamanho: filtro.tamanho })}`);

/** Waquinhas e Rats mais recentes. */
export const listarPlanos = (busca: string) => buscar<Pagina<GrupoNaLista>>(`/grupos${consulta({ busca, ordem: "atualizacao", direcao: "desc", pagina: 1, tamanho: 20 })}`);

export interface Pendencia {
  id: string;
  nome: string;
  valor: string;
  criadaEm: string;
  voluntaria: boolean;
  observacaoDaSaida: string | null;
  decisao: "ignorada" | "redistribuida" | null;
  decididaEm: string | null;
  decididaPorNome: string | null;
  observacaoDaDecisao: string | null;
  partes: { nome: string; valor: string }[];
}

export interface Saida {
  id: string;
  pessoaId: string;
  nome: string;
  autorNome: string;
  voluntaria: boolean;
  observacao: string | null;
  em: string;
}

export interface SituacaoDoGrupo {
  souCriador: boolean;
  membros: { pessoaId: string; nome: string; criador: boolean; souEu: boolean; administrador: boolean }[];
  pendencias: Pendencia[];
  saidas: Saida[];
}

const doGrupo = (tipo: TipoDeGrupo, id: string) => `/grupos/${tipo}/${encodeURIComponent(id)}`;

export const obterSituacao = (tipo: TipoDeGrupo, id: string) => buscar<SituacaoDoGrupo>(`${doGrupo(tipo, id)}/situacao`);

export async function definirAdministradores(tipo: TipoDeGrupo, id: string, pessoas: string[]): Promise<void> {
  await enviar(`${doGrupo(tipo, id)}/administradores`, { pessoas });
}

export async function registrarSaida(tipo: TipoDeGrupo, id: string, pessoaId: string, observacao: string): Promise<void> {
  await enviar(`${doGrupo(tipo, id)}/saidas`, { pessoaId, observacao });
}

export async function decidirPendencia(tipo: TipoDeGrupo, id: string, pendenciaId: string, decisao: "ignorada" | "redistribuida", observacao: string): Promise<void> {
  await enviar(`${doGrupo(tipo, id)}/pendencias/${encodeURIComponent(pendenciaId)}`, { decisao, observacao });
}

export interface LinkDeConvite {
  token: string;
  cota: string | null;
  expiraEm: string;
  usos: number;
}

export const obterLink = async (tipo: TipoDeGrupo, id: string) => (await buscar<{ link: LinkDeConvite | null }>(`${doGrupo(tipo, id)}/link`)).link;

export async function gerarLink(tipo: TipoDeGrupo, id: string, cota: string | null): Promise<LinkDeConvite> {
  const resposta = await enviar(`${doGrupo(tipo, id)}/link`, { cota });
  return ((await resposta.json()) as { link: LinkDeConvite }).link;
}

export async function cancelarLink(tipo: TipoDeGrupo, id: string): Promise<void> {
  await enviar(`${doGrupo(tipo, id)}/link/revogar`, {});
}

export async function conferirEmail(tipo: TipoDeGrupo, id: string, email: string): Promise<void> {
  await enviar(`${doGrupo(tipo, id)}/link/conferir-email`, { email });
}

export interface ConvitePorLink {
  tipo: TipoDeGrupo;
  grupoId: string;
  nomeDoGrupo: string;
  cota: string | null;
  expiraEm: string;
  jaParticipo: boolean;
  /** Quem já participa e administra abre a visão de organizador. */
  administro?: boolean;
}

export const verLink = (token: string) => buscar<ConvitePorLink>(`/links/${encodeURIComponent(token)}`);

export interface ConviteAcompanhado {
  id: string;
  nome: string;
  estado: "pendente" | "aceito" | "recusado";
  criadoEm: string;
}

export const listarConvitesEnviadosDoRats = async (ratsId: string) => (await buscar<{ itens: ConviteAcompanhado[] }>(`/rats/${ratsId}/convites`)).itens;

export async function aceitarLink(token: string): Promise<ConvitePorLink> {
  const resposta = await enviar(`/links/${encodeURIComponent(token)}/aceitar`, {});
  return resposta.json();
}

export interface CabecalhoDoGrupo {
  nome: string;
  descricao: string | null;
  temImagem: boolean;
  souCriador: boolean;
  /** Só Waquinha; nula nas antigas em que ninguém escolheu uma. */
  categoria: string | null;
  participantes: number;
  /** Soma das cotas ativas (Waquinha) ou das despesas vigentes (Rats). */
  total: string;
  /** Meta da Waquinha; não é o arrecadado. */
  valorProspectado: string | null;
  /** Cota sugerida em convites novos; só o criador recebe. */
  cotaPorParticipante: string | null;
  arrecadado: string | null;
  /** `souCriador` vale para quem administra; `souDono`, só para quem criou o grupo. */
  souDono: boolean;
  exibirFaltantes: boolean;
}

export const obterCabecalho = (tipo: TipoDeGrupo, id: string) => buscar<CabecalhoDoGrupo>(`${doGrupo(tipo, id)}/cabecalho`);

export async function editarGrupo(
  tipo: TipoDeGrupo,
  id: string,
  /** Meta e cota ausentes mantêm o valor; texto vazio apaga. */
  dados: { nome: string; descricao: string; imagem: string | null; removerImagem: boolean; valorProspectado?: string; cotaPorParticipante?: string; categoria?: string; exibirFaltantes?: boolean },
): Promise<void> {
  // A edição grava valores finais (não soma nada), então repetir o mesmo pedido é seguro.
  await repetirSeFalhar(() => enviar(`${doGrupo(tipo, id)}/edicao`, dados, {}, ESPERA_DA_IMAGEM));
}

export const urlDaImagemDoGrupo = (tipo: TipoDeGrupo, id: string, versao = 0) => `${BASE}${doGrupo(tipo, id)}/imagem?v=${versao}`;

export interface EdicaoDoGrupo {
  id: string;
  autorNome: string;
  em: string;
  detalhe: string;
}

export const listarEdicoes = (tipo: TipoDeGrupo, id: string, pagina = 1) =>
  buscar<Pagina<EdicaoDoGrupo>>(`${doGrupo(tipo, id)}/edicoes${consulta({ pagina })}`);

export interface PerfilDoMembro {
  /** Nulo se a pessoa ainda não usou o app desde que o registro passou a existir. */
  ultimoAcesso: string | null;
  pessoaId: string;
  /** Apelido, ou o nome completo quando não há apelido. */
  nome: string;
  nomeCompleto: string | null;
  criador: boolean;
  souEu: boolean;
  temFoto: boolean;
  telefone: string | null;
  chavesPix: { tipo: TipoDeChavePix; valor: string }[];
  gruposEmComum: { tipo: TipoDeGrupo; id: string; nome: string; souCriador: boolean }[];
}

export const obterPerfilDoMembro = (tipo: TipoDeGrupo, id: string, pessoaId: string) =>
  buscar<PerfilDoMembro>(`${doGrupo(tipo, id)}/membros/${encodeURIComponent(pessoaId)}/perfil`);

export async function excluirGrupo(tipo: TipoDeGrupo, id: string): Promise<void> {
  await enviar(`${doGrupo(tipo, id)}/excluir`, { confirmar: true });
}

export type TipoDeAcerto = "receber" | "pagar";
export type FiltroDeAcertos = "todos" | "receber" | "pagar" | "baixados";

export interface PedidoDeAcerto {
  tipo: TipoDeAcerto;
  nome: string;
  descricao: string;
  data: string;
  categoria: string;
  valor: string;
  chavePix: string;
  /** Só na criação: acima de 1, `valor` é o total e `data` o primeiro vencimento. */
  parcelas?: number;
  /** Só na criação. */
  frequencia?: FrequenciaDeAcerto;
  /** Só com frequência "personalizado": de quantos em quantos dias. */
  intervaloDias?: number;
  /** Só na criação: já pago na hora, abatido do total e registrado como pagamento. */
  entrada?: string;
}

export type FrequenciaDeAcerto = "avista" | "mensal" | "bimestral" | "trimestral" | "semestral" | "anual" | "personalizado";

/** O carnê inteiro: soma das parcelas, o que já entrou e quantas estão quitadas. */
export interface Compromisso {
  total: string;
  pago: string;
  restante: string;
  parcelas: number;
  quitadas: number;
}

export interface PagamentoDeAcerto {
  id: string;
  valor: string;
  data: string;
  observacao: string | null;
  registradoEm: string;
  /** Cancelado continua no histórico, sem contar. */
  canceladoEm: string | null;
  /** "quitacao_desfeita" quando o cancelamento veio de desfazer a quitação. */
  motivoDoCancelamento?: string | null;
}

/** A última quitação, se ainda puder ser desfeita. `operacao` volta no pedido de desfazer. */
export interface QuitacaoDesfazivel {
  disponivel: boolean;
  valor?: string;
  operacao?: string;
  pagamentos?: number;
}

export interface Acerto extends Omit<PedidoDeAcerto, "chavePix" | "parcelas" | "frequencia" | "intervaloDias"> {
  id: string;
  chavePix: string | null;
  criadoEm: string;
  atualizadoEm: string;
  baixadoEm: string | null;
  parcelamentoId: string | null;
  parcela: number | null;
  parcelas: number | null;
  parcelasBaixadas: number | null;
  pago: string;
  restante: string;
  frequencia: FrequenciaDeAcerto | null;
  intervaloDias: number | null;
  compromisso: Compromisso | null;
}

export interface VisaoDosAcertos extends Pagina<Acerto> {
  aReceber: string;
  aPagar: string;
  liquido: string;
}

export const listarAcertos = (filtro: FiltroDeAcertos, pagina: number, tamanho: number, busca = "") => buscar<VisaoDosAcertos>(`/acertos${consulta({ filtro, busca, pagina, tamanho })}`);

export const obterAcerto = (id: string) => buscar<Acerto>(`/acertos/${encodeURIComponent(id)}`);

export async function criarAcerto(pedido: PedidoDeAcerto, chave: string): Promise<void> {
  await enviar("/acertos", pedido, { "Idempotency-Key": chave });
}

export async function editarAcerto(id: string, pedido: PedidoDeAcerto): Promise<void> {
  await enviar(`/acertos/${encodeURIComponent(id)}`, pedido);
}

export async function baixarAcerto(id: string): Promise<void> {
  await enviar(`/acertos/${encodeURIComponent(id)}/baixar`, {});
}

const doParcelamento = (id: string) => `/acertos/parcelamentos/${encodeURIComponent(id)}`;

export const listarParcelas = async (id: string) => (await buscar<{ itens: Acerto[] }>(doParcelamento(id))).itens;

export async function editarParcelamento(id: string, pedido: PedidoDeAcerto): Promise<void> {
  await enviar(doParcelamento(id), pedido);
}

/** Paga de uma vez o que falta; repetir o pedido não grava de novo. */
export async function quitarParcelamento(id: string): Promise<void> {
  await enviar(`${doParcelamento(id)}/quitar`, {});
}

export async function registrarEntradaDoParcelamento(id: string, entrada: { valor: string; data: string; observacao: string }, chave: string): Promise<void> {
  await enviar(`${doParcelamento(id)}/entradas`, entrada, { "Idempotency-Key": chave });
}

/** Remove só as parcelas em aberto. */
export async function excluirParcelamento(id: string): Promise<void> {
  await enviar(`${doParcelamento(id)}/excluir`, {});
}

const pagamentosDo = (id: string) => `/acertos/${encodeURIComponent(id)}/pagamentos`;

export const listarPagamentosDoAcerto = async (id: string) => (await buscar<{ itens: PagamentoDeAcerto[] }>(pagamentosDo(id))).itens;

export async function registrarPagamentoDoAcerto(id: string, pagamento: { valor: string; data: string; observacao: string }, chave: string): Promise<void> {
  await enviar(pagamentosDo(id), pagamento, { "Idempotency-Key": chave });
}

export async function cancelarPagamentoDoAcerto(id: string, pagamentoId: string): Promise<void> {
  await enviar(`${pagamentosDo(id)}/${encodeURIComponent(pagamentoId)}/cancelar`, {});
}

const quitacaoDo = (id: string, doConjunto: boolean) => (doConjunto ? doParcelamento(id) : `/acertos/${encodeURIComponent(id)}`);

export const ultimaQuitacao = (id: string, doConjunto = false) => buscar<QuitacaoDesfazivel>(`${quitacaoDo(id, doConjunto)}/ultima-quitacao`);

/** Reverte só a última quitação: o histórico fica e o acerto volta aos pendentes. */
export async function desfazerUltimaQuitacao(id: string, operacao: string, doConjunto = false): Promise<void> {
  await enviar(`${quitacaoDo(id, doConjunto)}/desfazer-quitacao`, { operacao });
}

export async function excluirAcerto(id: string): Promise<void> {
  await enviar(`/acertos/${encodeURIComponent(id)}/excluir`, {});
}
