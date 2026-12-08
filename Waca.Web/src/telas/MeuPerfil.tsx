import { useEffect, useState } from "react";
import {
  adicionarChavePix,
  enviarFoto,
  obterPerfil,
  removerChavePix,
  removerFoto,
  sair,
  sairDeTodos,
  salvarPerfil,
  salvarTema,
  urlDaFoto,
  type Perfil,
  type TipoDeChavePix,
} from "../api";
import { lerComoBase64 } from "../componentes/Arquivo";
import { Cabecalho } from "../componentes/Cabecalho";
import { EnvioDeImagem } from "../componentes/EnvioDeImagem";
import { Icone } from "../componentes/Icone";
import { ListaDeModos } from "../componentes/Modos";
import { PreferenciasDeAvisos } from "../componentes/Notificacoes";
import { Modal } from "../componentes/Modal";
import { mensagemDe } from "../mensagens";
import { GerenciarUsuarios } from "../componentes/GerenciarUsuarios";

const TEMAS: { valor: EscolhaDeTema; texto: string; icone: string }[] = [
  { valor: "claro", texto: "Claro", icone: "sun" },
  { valor: "escuro", texto: "Escuro", icone: "moon-stars" },
  { valor: "automatico", texto: "Automático", icone: "circle-half" },
];

const TIPOS: Record<TipoDeChavePix, string> = { cpf: "CPF", cnpj: "CNPJ", email: "E-mail", telefone: "Telefone", aleatoria: "Aleatória" };
export function MeuPerfil({ aoSair, administrador, abrirAvisos }: { aoSair: () => void; administrador: boolean; abrirAvisos?: boolean }) {
  const [perfil, setPerfil] = useState<Perfil | null>(null);
  const [nome, setNome] = useState("");
  const [apelido, setApelido] = useState("");
  const [telefone, setTelefone] = useState("");
  const [mostrarTelefone, setMostrarTelefone] = useState(false);
  const [cpf, setCpf] = useState("");
  const [email, setEmail] = useState("");
  const [tipo, setTipo] = useState<TipoDeChavePix>("email");
  const [chave, setChave] = useState("");
  const [versaoDaFoto, setVersaoDaFoto] = useState(() => Date.now());
  const [erro, setErro] = useState<{ onde: "foto" | "dados" | "pix" | "sessao" | "carga" | "tema"; texto: string } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [trabalhando, setTrabalhando] = useState(false);
  const [tema, setTema] = useState(() => window.wacaTema.escolha());
  const [saida, setSaida] = useState<{ todos: boolean } | null>(null);
  const [ajuda, setAjuda] = useState(false);
  const [removendoFoto, setRemovendoFoto] = useState(false);

  function aplicar(p: Perfil) {
    setPerfil(p);
    setNome(p.nome ?? "");
    setApelido(p.apelido ?? "");
    setTelefone(p.telefone ?? "");
    setMostrarTelefone(p.mostrarTelefone);
    setCpf("");
    setEmail(p.email);
  }

  useEffect(() => {
    obterPerfil()
      .then(aplicar)
      .catch((f) => setErro({ onde: "carga", texto: mensagemDe(f) }));
  }, []);

  async function executar(onde: "foto" | "dados" | "pix" | "sessao" | "tema", acao: () => Promise<void>, sucesso?: string) {
    setErro(null);
    setAviso(null);
    setTrabalhando(true);
    try {
      await acao();
      if (sucesso) setAviso(sucesso);
    } catch (falha) {
      setErro({ onde, texto: mensagemDe(falha) });
    } finally {
      setTrabalhando(false);
    }
  }

  const recarregar = async () => aplicar(await obterPerfil());

  async function enviarNovaFoto(arquivo: File) {
    let enviou = false;
    await executar(
      "foto",
      async () => {
        await enviarFoto(await lerComoBase64(arquivo));
        enviou = true;
        setVersaoDaFoto(Date.now());
        await recarregar();
      },
      "Foto atualizada.",
    );
    return enviou;
  }

  const mensagemDeErro = (onde: string) =>
    erro?.onde === onde && (
      <p className="erro" role="alert">
        {erro.texto}
      </p>
    );

  return (
    <main className="pagina">
      <Cabecalho />
      <h1>Meu perfil</h1>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      {mensagemDeErro("carga")}

      <section className="cartao ajuda-comecar" aria-labelledby="ajuda-comecar">
        <h2 id="ajuda-comecar">Ajuda para começar</h2>
        <p className="apoio">Reveja como juntar, dividir e acertar com o Waca.</p>
        <button type="button" className="secundario" onClick={() => setAjuda(true)}>
          Conhecer os modos
        </button>
      </section>
      <PreferenciasDeAvisos aberta={abrirAvisos} />

      {perfil && (
        <>
          <section className="secao saudacao foto-do-perfil" aria-label="Foto de perfil">
            {perfil.temFoto ? (
              <img className="avatar grande-avatar" src={urlDaFoto(versaoDaFoto)} alt="Sua foto de perfil" />
            ) : (
              <span className="avatar grande-avatar vazio-avatar" aria-hidden="true">
                {(perfil.nome ?? (perfil.email || "?")).charAt(0).toUpperCase()}
              </span>
            )}
            <div className="acoes">
              <EnvioDeImagem
                rotulo={perfil.temFoto ? "Trocar foto" : "Importar foto"}
                desabilitado={trabalhando}
                aoRecusar={(texto) => setErro({ onde: "foto", texto })}
                aoEscolher={enviarNovaFoto}
                formato="perfil"
                textoConcluido="Imagem enviada"
              />
              {perfil.temFoto && (
                <button type="button" className="secundario" disabled={trabalhando} onClick={() => setRemovendoFoto(true)}>
                  Remover
                </button>
              )}
            </div>
          </section>
          {!removendoFoto && mensagemDeErro("foto")}
          {removendoFoto && (
            <Modal titulo="Remover foto?" aoFechar={() => setRemovendoFoto(false)}>
              <p>Seu perfil passa a mostrar o avatar padrão. Os outros dados continuam iguais.</p>
              <button
                type="button"
                className="perigo largo"
                disabled={trabalhando}
                onClick={() =>
                  void executar("foto", async () => {
                    await removerFoto();
                    setRemovendoFoto(false);
                    await recarregar();
                  }, "Foto removida.")
                }
              >
                Remover foto
              </button>
              <button type="button" className="secundario" onClick={() => setRemovendoFoto(false)}>
                Cancelar
              </button>
              {mensagemDeErro("foto")}
            </Modal>
          )}

          <form
            className="cartao"
            noValidate
            onSubmit={(e) => {
              e.preventDefault();
              void executar(
                "dados",
                async () => aplicar(await salvarPerfil({ nome, apelido, telefone, mostrarTelefone, ...(perfil.emailEditavel ? { email: email.trim() } : {}), ...(cpf.trim() ? { cpf: cpf.trim() } : {}) })),
                "Dados salvos.",
              );
            }}
          >
            <label htmlFor="p-nome">Nome completo</label>
            <input id="p-nome" autoComplete="name" value={nome} maxLength={120} onChange={(e) => setNome(e.target.value)} />
            <label htmlFor="p-apelido">Apelido</label>
            <input id="p-apelido" autoComplete="nickname" value={apelido} maxLength={120} onChange={(e) => setApelido(e.target.value)} aria-describedby="p-apelido-ajuda" />
            <p id="p-apelido-ajuda" className="apoio">
              É como você aparece para quem divide grupos com você. Em branco, vale o nome completo.
            </p>
            <label htmlFor="p-email">E-mail</label>
            <input
              id="p-email"
              type="email"
              autoComplete="email"
              value={perfil.emailEditavel ? email : perfil.email}
              readOnly={!perfil.emailEditavel}
              onChange={(e) => setEmail(e.target.value)}
              aria-describedby="p-email-ajuda"
            />
            <p id="p-email-ajuda" className="apoio">
              {perfil.emailEditavel ? "Opcional, apenas para contato. Não é usado para entrar." : "E-mail já vinculado à conta. A troca ainda não está disponível."}
            </p>
            <label htmlFor="p-telefone">Telefone</label>
            <input id="p-telefone" type="tel" autoComplete="tel" placeholder="(11) 91234-5678" value={telefone} onChange={(e) => setTelefone(e.target.value)} />
            <label className="confirmacao">
              <input type="checkbox" checked={mostrarTelefone} onChange={(e) => setMostrarTelefone(e.target.checked)} /> Mostrar meu telefone a quem divide grupos comigo
            </label>
            {perfil.cpfDeAcesso ? (
              <>
                <label htmlFor="p-cpf">CPF</label>
                <input id="p-cpf" value={perfil.cpfMascarado ?? ""} readOnly aria-describedby="p-cpf-ajuda" />
                <p id="p-cpf-ajuda" className="apoio">
                  É o CPF usado para entrar. Para corrigir, fale com o administrador.
                </p>
              </>
            ) : (
              <>
                <label htmlFor="p-cpf">CPF</label>
                <input
                  id="p-cpf"
                  inputMode="numeric"
                  autoComplete="off"
                  placeholder={perfil.cpfMascarado ?? "000.000.000-00"}
                  value={cpf}
                  onChange={(e) => setCpf(e.target.value)}
                  aria-describedby="p-cpf-ajuda"
                />
                <p id="p-cpf-ajuda" className="apoio">
                  {perfil.cpfMascarado ? `Cadastrado: ${perfil.cpfMascarado}. Preencha só se quiser trocar.` : "Guardado cifrado e exibido sempre mascarado."}
                </p>
                {perfil.cpfMascarado && (
                  <button
                    type="button"
                    className="secundario"
                    disabled={trabalhando}
                    onClick={() => void executar("dados", async () => aplicar(await salvarPerfil({ cpf: "" })), "CPF removido.")}
                  >
                    Remover CPF
                  </button>
                )}
              </>
            )}
            {mensagemDeErro("dados")}
            <button className="principal" disabled={trabalhando}>
              Salvar dados
            </button>
          </form>

          <section className="secao" aria-labelledby="pix">
            <h2 id="pix">Chaves PIX</h2>
            <p className="apoio">Quem divide uma Waquinha com você vê estas chaves. Uma chave do tipo CPF mostra o seu CPF a essas pessoas.</p>
            {perfil.chavesPix.length === 0 ? (
              <p className="vazio">Nenhuma chave cadastrada.</p>
            ) : (
              <ul className="lista">
                {perfil.chavesPix.map((c) => (
                  <li key={c.id} className="item convite">
                    <span className="apoio">{TIPOS[c.tipo]}</span>
                    <strong className="valor-simples">{c.valor}</strong>
                    <div className="acoes">
                      <button
                        className="secundario"
                        disabled={trabalhando}
                        onClick={() =>
                          void executar("pix", async () => {
                            await removerChavePix(c.id);
                            await recarregar();
                          }, "Chave removida.")
                        }
                      >
                        Remover
                      </button>
                    </div>
                  </li>
                ))}
              </ul>
            )}
            <form
              className="cartao"
              noValidate
              onSubmit={(e) => {
                e.preventDefault();
                void executar("pix", async () => {
                  await adicionarChavePix(tipo, chave.trim());
                  setChave("");
                  await recarregar();
                }, "Chave adicionada.");
              }}
            >
              <label htmlFor="pix-tipo">Tipo</label>
              <select id="pix-tipo" value={tipo} onChange={(e) => setTipo(e.target.value as TipoDeChavePix)}>
                {Object.entries(TIPOS).map(([valor, texto]) => (
                  <option key={valor} value={valor}>
                    {texto}
                  </option>
                ))}
              </select>
              <label htmlFor="pix-valor">Chave</label>
              <input id="pix-valor" autoComplete="off" value={chave} onChange={(e) => setChave(e.target.value)} />
              {mensagemDeErro("pix")}
              <button className="principal" disabled={trabalhando || !chave.trim()}>
                Adicionar chave
              </button>
            </form>
          </section>
        </>
      )}

      <fieldset className="secao temas">
        <legend>Aparência</legend>
        <div>
          {TEMAS.map((t) => (
            <label key={t.valor} className={tema === t.valor ? "marcado" : undefined}>
              <input
                type="radio"
                name="tema"
                className="so-leitor"
                checked={tema === t.valor}
                onChange={() => {
                  // Muda na hora; o servidor só guarda para os outros aparelhos.
                  setTema(t.valor);
                  window.wacaTema.definir(t.valor);
                  void executar("tema", () => salvarTema(t.valor));
                }}
              />
              <Icone nome={t.icone} />
              {t.texto}
            </label>
          ))}
        </div>
        <p className="apoio">Automático acompanha o tema do seu aparelho.</p>
        {mensagemDeErro("tema")}
      </fieldset>

      {ajuda && (
        <Modal titulo="Conheça os modos" aoFechar={() => setAjuda(false)}>
          <div className="ajuda-modos">
            <p className="apoio">Juntar, dividir e acertar.</p>
            <ListaDeModos
              aoEscolher={(destino) => {
                setAjuda(false);
                window.location.hash = destino;
              }}
            />
            <button type="button" className="discreto bloco" onClick={() => setAjuda(false)}>
              Voltar ao perfil
            </button>
          </div>
        </Modal>
      )}

      {administrador && <GerenciarUsuarios />}

      <div className="secao centro">
        <button type="button" className="sair" onClick={() => setSaida({ todos: false })}>
          <Icone nome="box-arrow-right" /> Sair
        </button>
      </div>
      {saida && (
        <Modal titulo="Sair" aoFechar={() => setSaida(null)}>
          <p>Tem certeza de que deseja sair da sua conta?</p>
          <label className="confirmacao">
            <input type="checkbox" checked={saida.todos} onChange={(e) => setSaida({ todos: e.target.checked })} /> Sair de todos os dispositivos
          </label>
          {mensagemDeErro("sessao")}
          <button
            type="button"
            className="perigo largo"
            disabled={trabalhando}
            onClick={() =>
              void executar("sessao", async () => {
                await (saida.todos ? sairDeTodos() : sair());
                aoSair();
              })
            }
          >
            Confirmar saída
          </button>
          <button type="button" className="secundario" onClick={() => setSaida(null)}>
            Cancelar
          </button>
        </Modal>
      )}

      <p className="versao">Versão do aplicativo: {__VERSAO__}</p>
    </main>
  );
}
