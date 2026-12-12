import { useCallback, useEffect, useState } from "react";
import {
  adicionarChavePixDoUsuario,
  definirFotoDoUsuario,
  editarUsuario,
  listarUsuarios,
  obterUsuario,
  redefinirSenhaDoUsuario,
  removerChavePixDoUsuario,
  urlDaFotoDoUsuario,
  type EdicaoDeUsuario,
  type Pagina,
  type UsuarioAdministrado,
  type UsuarioDaLista,
} from "../api";
import { LIMITE_DA_IMAGEM, lerComoBase64 } from "../componentes/Arquivo";
import { mascararCpf } from "../componentes/Cpf";
import { NovoUsuario } from "../componentes/GerenciarUsuarios";
import { Icone } from "../componentes/Icone";
import { Modal } from "../componentes/Modal";
import { Paginacao } from "../componentes/Paginacao";
import { mensagemDe } from "../mensagens";

const TAMANHO = 10;
const TIPOS_DE_PIX = [
  ["cpf", "CPF"],
  ["cnpj", "CNPJ"],
  ["email", "E-mail"],
  ["telefone", "Telefone"],
  ["aleatoria", "Aleatória"],
] as const;

/** Área do administrador. A API confere a permissão a cada pedido; o menu só evita o caminho inútil. */
export function Painel() {
  const [digitado, setDigitado] = useState("");
  const [busca, setBusca] = useState("");
  const [pagina, setPagina] = useState(1);
  const [dados, setDados] = useState<Pagina<UsuarioDaLista> | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [novo, setNovo] = useState(false);
  const [editando, setEditando] = useState<string | null>(null);
  const [versao, setVersao] = useState(0);

  // A busca espera a pessoa parar de digitar e volta sempre para a primeira página.
  useEffect(() => {
    const espera = setTimeout(() => {
      setBusca((atual) => {
        if (atual !== digitado.trim()) setPagina(1);
        return digitado.trim();
      });
    }, 300);
    return () => clearTimeout(espera);
  }, [digitado]);

  useEffect(() => {
    let vigente = true;
    listarUsuarios(busca, pagina, TAMANHO)
      .then((p) => {
        if (!vigente) return;
        setErro(null);
        setDados(p);
      })
      .catch((f) => vigente && setErro(mensagemDe(f)));
    return () => {
      vigente = false;
    };
  }, [busca, pagina, versao]);

  const atualizar = useCallback(() => setVersao((v) => v + 1), []);

  return (
    <main className="pagina" aria-labelledby="titulo-painel">
      <h1 id="titulo-painel">Painel</h1>
      <p className="apoio">Usuários cadastrados. Só administradores veem esta área.</p>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <div className="acoes">
        <button
          type="button"
          className="principal"
          onClick={() => {
            setAviso(null);
            setNovo(true);
          }}
        >
          <Icone nome="person-plus" /> Adicionar usuário
        </button>
      </div>
      <label htmlFor="busca-usuario" className="so-leitor">
        Buscar usuário pelo nome
      </label>
      <input id="busca-usuario" type="search" autoComplete="off" placeholder="Buscar usuário pelo nome..." value={digitado} onChange={(e) => setDigitado(e.target.value)} />
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {!dados && !erro && <p className="apoio">Carregando…</p>}
      {dados && dados.itens.length === 0 && <p className="apoio">{busca ? "Nenhum usuário encontrado para essa busca." : "Nenhum usuário cadastrado."}</p>}
      {dados && dados.itens.length > 0 && (
        <div className="tabela-rolavel">
          <table className="tabela-usuarios">
            <thead>
              <tr>
                <th scope="col">Nome</th>
                <th scope="col">CPF</th>
                <th scope="col">
                  <span className="so-leitor">Ações</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {dados.itens.map((u) => (
                <tr key={u.id}>
                  <td>
                    {u.nome ?? "Sem nome"}
                    {u.papel === "admin" && <span className="selo-situacao quitado"> Administrador</span>}
                  </td>
                  <td>{u.cpfMascarado}</td>
                  <td>
                    <button type="button" className="secundario" aria-label={`Editar ${u.nome ?? "usuário"}`} title="Editar" onClick={() => setEditando(u.id)}>
                      <Icone nome="pencil" />
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {dados && <Paginacao pagina={dados.pagina} total={dados.total} totalDePaginas={dados.totalDePaginas} aoMudar={setPagina} />}

      {novo && (
        <NovoUsuario
          aoFechar={() => setNovo(false)}
          aoCadastrar={() => {
            setNovo(false);
            setAviso("Usuário cadastrado com sucesso!");
            atualizar();
          }}
        />
      )}
      {editando && (
        <EditarUsuario
          id={editando}
          aoFechar={() => setEditando(null)}
          aoSalvar={(mensagem) => {
            setEditando(null);
            setAviso(mensagem);
            atualizar();
          }}
        />
      )}
    </main>
  );
}

function EditarUsuario({ id, aoFechar, aoSalvar }: { id: string; aoFechar: () => void; aoSalvar: (mensagem: string) => void }) {
  const [original, setOriginal] = useState<UsuarioAdministrado | null>(null);
  const [form, setForm] = useState({ nome: "", apelido: "", cpf: "", telefone: "", email: "", mostrarTelefone: false });
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [versaoDaFoto, setVersaoDaFoto] = useState(0);
  const [pix, setPix] = useState({ tipo: "email", valor: "" });
  const [confirmarCpf, setConfirmarCpf] = useState(false);

  const carregar = useCallback(async () => {
    const u = await obterUsuario(id);
    setOriginal(u);
    setForm({
      nome: u.nome ?? "",
      apelido: u.apelido ?? "",
      cpf: u.cpf ? mascararCpf(u.cpf) : "",
      telefone: u.telefone ?? "",
      email: u.emailDeContato ?? "",
      mostrarTelefone: u.mostrarTelefone,
    });
  }, [id]);

  useEffect(() => {
    carregar().catch((f) => setErro(mensagemDe(f)));
  }, [carregar]);

  /** Só o que mudou vai para a API: o resto não é sobrescrito. */
  function alteracoes(): EdicaoDeUsuario {
    if (!original) return {};
    const mudou: EdicaoDeUsuario = {};
    if (form.nome !== (original.nome ?? "")) mudou.nome = form.nome;
    if (form.apelido !== (original.apelido ?? "")) mudou.apelido = form.apelido;
    if (form.cpf.replace(/\D/g, "") !== (original.cpf ?? "")) mudou.cpf = form.cpf;
    if (form.telefone !== (original.telefone ?? "")) mudou.telefone = form.telefone;
    if (form.email !== (original.emailDeContato ?? "")) mudou.email = form.email;
    if (form.mostrarTelefone !== original.mostrarTelefone) mudou.mostrarTelefone = form.mostrarTelefone;
    return mudou;
  }

  const mudancas = alteracoes();
  const temMudanca = Object.keys(mudancas).length > 0;

  async function salvar() {
    setErro(null);
    setOcupado(true);
    try {
      await editarUsuario(id, mudancas);
      aoSalvar("Usuário atualizado com sucesso.");
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
      setConfirmarCpf(false);
    }
  }

  async function executar(acao: () => Promise<void>) {
    setErro(null);
    try {
      await acao();
      await carregar();
    } catch (f) {
      setErro(mensagemDe(f));
    }
  }

  async function enviarFoto(arquivo: File | undefined) {
    if (!arquivo) return;
    if (arquivo.size > LIMITE_DA_IMAGEM) {
      setErro("A foto deve ser PNG, JPEG ou WebP, com até 1 MB.");
      return;
    }
    await executar(async () => {
      await definirFotoDoUsuario(id, await lerComoBase64(arquivo));
      setVersaoDaFoto((v) => v + 1);
    });
  }

  return (
    <Modal titulo="Editar usuário" aoFechar={aoFechar}>
      {!original && !erro && <p className="apoio">Carregando…</p>}
      {original && (
        <>
          <form
            noValidate
            onSubmit={(e) => {
              e.preventDefault();
              // Trocar o CPF muda o acesso da pessoa: pede confirmação antes.
              if (mudancas.cpf !== undefined) setConfirmarCpf(true);
              else void salvar();
            }}
          >
            <label htmlFor="e-nome">Nome completo</label>
            <input id="e-nome" maxLength={120} autoComplete="off" value={form.nome} onChange={(e) => setForm({ ...form, nome: e.target.value })} />
            <label htmlFor="e-apelido">Apelido</label>
            <input id="e-apelido" maxLength={120} autoComplete="off" value={form.apelido} onChange={(e) => setForm({ ...form, apelido: e.target.value })} />
            <label htmlFor="e-cpf">CPF</label>
            <input id="e-cpf" inputMode="numeric" autoComplete="off" placeholder="000.000.000-00" value={form.cpf} onChange={(e) => setForm({ ...form, cpf: mascararCpf(e.target.value) })} />
            {original.emailDaConta && (
              <>
                <label htmlFor="e-conta">E-mail da conta</label>
                <input id="e-conta" value={original.emailDaConta} readOnly />
              </>
            )}
            <label htmlFor="e-email">E-mail de contato</label>
            <input id="e-email" type="email" maxLength={254} autoComplete="off" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />
            <label htmlFor="e-telefone">Telefone</label>
            <input id="e-telefone" inputMode="tel" autoComplete="off" value={form.telefone} onChange={(e) => setForm({ ...form, telefone: e.target.value })} />
            <label className="confirmacao">
              <input type="checkbox" checked={form.mostrarTelefone} onChange={(e) => setForm({ ...form, mostrarTelefone: e.target.checked })} /> Mostrar o telefone aos membros dos grupos
            </label>
            {erro && (
              <p className="erro" role="alert">
                {erro}
              </p>
            )}
            <button className="principal" disabled={ocupado || !temMudanca}>
              {ocupado ? "Salvando…" : "Salvar"}
            </button>
            <button type="button" className="secundario" onClick={aoFechar}>
              Cancelar
            </button>
          </form>

          <section className="secao" aria-labelledby="e-fotos">
            <h3 id="e-fotos">Foto</h3>
            {original.temFoto || versaoDaFoto > 0 ? <img className="foto-do-usuario" alt="Foto atual do usuário" src={urlDaFotoDoUsuario(id, versaoDaFoto)} width={72} height={72} /> : <p className="apoio">Sem foto.</p>}
            <input type="file" accept="image/png,image/jpeg,image/webp" aria-label="Escolher nova foto" onChange={(e) => void enviarFoto(e.target.files?.[0])} />
            {original.temFoto && (
              <button
                type="button"
                className="secundario"
                onClick={() =>
                  void executar(async () => {
                    await definirFotoDoUsuario(id, null);
                    setVersaoDaFoto(0);
                  })
                }
              >
                Remover foto
              </button>
            )}
          </section>

          <section className="secao" aria-labelledby="e-pix">
            <h3 id="e-pix">Chaves PIX</h3>
            {original.chavesPix.length === 0 && <p className="apoio">Nenhuma chave cadastrada.</p>}
            <ul className="lista-simples">
              {original.chavesPix.map((c) => (
                <li key={c.id}>
                  {c.tipo}: {c.valor}{" "}
                  <button type="button" className="discreto" aria-label={`Remover a chave ${c.valor}`} onClick={() => void executar(() => removerChavePixDoUsuario(id, c.id))}>
                    <Icone nome="trash" />
                  </button>
                </li>
              ))}
            </ul>
            <label htmlFor="e-pix-tipo">Tipo da chave</label>
            <select id="e-pix-tipo" value={pix.tipo} onChange={(e) => setPix({ ...pix, tipo: e.target.value })}>
              {TIPOS_DE_PIX.map(([valor, nome]) => (
                <option key={valor} value={valor}>
                  {nome}
                </option>
              ))}
            </select>
            <label htmlFor="e-pix-valor">Chave</label>
            <input id="e-pix-valor" autoComplete="off" maxLength={140} value={pix.valor} onChange={(e) => setPix({ ...pix, valor: e.target.value })} />
            <button
              type="button"
              className="secundario"
              disabled={!pix.valor.trim()}
              onClick={() =>
                void executar(async () => {
                  await adicionarChavePixDoUsuario(id, pix.tipo, pix.valor);
                  setPix({ ...pix, valor: "" });
                })
              }
            >
              Adicionar chave
            </button>
          </section>

          <RedefinirSenha id={id} nome={original.nome ?? "este usuário"} aoRedefinir={() => aoSalvar("Senha redefinida. O usuário foi desconectado de todos os dispositivos.")} />
        </>
      )}
      {erro && !original && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {confirmarCpf && (
        <Modal titulo="Confirmar troca de CPF" aoFechar={() => setConfirmarCpf(false)}>
          <p>
            O CPF é o acesso desta conta. Depois de salvar, {form.nome || "o usuário"} passa a entrar com o novo CPF. Grupos, histórico e permissões continuam os mesmos.
          </p>
          <button type="button" className="principal" disabled={ocupado} onClick={() => void salvar()}>
            Confirmar e salvar
          </button>
          <button type="button" className="secundario" onClick={() => setConfirmarCpf(false)}>
            Cancelar
          </button>
        </Modal>
      )}
    </Modal>
  );
}

/** Independente do restante da edição: a senha antiga nunca é pedida nem mostrada. */
function RedefinirSenha({ id, nome, aoRedefinir }: { id: string; nome: string; aoRedefinir: () => void }) {
  const [senha, setSenha] = useState("");
  const [confirmacao, setConfirmacao] = useState("");
  const [visivel, setVisivel] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [confirmando, setConfirmando] = useState(false);
  const [ocupado, setOcupado] = useState(false);
  const tipo = visivel ? "text" : "password";
  const diferentes = confirmacao !== "" && senha !== confirmacao;

  async function redefinir() {
    setOcupado(true);
    setErro(null);
    try {
      await redefinirSenhaDoUsuario(id, senha);
      aoRedefinir();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
      setConfirmando(false);
    }
  }

  return (
    <section className="secao" aria-labelledby="e-senha">
      <h3 id="e-senha">Redefinir senha</h3>
      <form
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          setErro(null);
          if (senha !== confirmacao) setErro("A confirmação não confere com a nova senha.");
          else setConfirmando(true);
        }}
      >
        <label htmlFor="rs-nova">Nova senha</label>
        <input id="rs-nova" type={tipo} autoComplete="new-password" maxLength={128} value={senha} onChange={(e) => setSenha(e.target.value)} />
        <label htmlFor="rs-confirmacao">Confirmar nova senha</label>
        <input id="rs-confirmacao" type={tipo} autoComplete="new-password" maxLength={128} value={confirmacao} onChange={(e) => setConfirmacao(e.target.value)} />
        <label className="confirmacao">
          <input type="checkbox" checked={visivel} onChange={(e) => setVisivel(e.target.checked)} /> Mostrar senha
        </label>
        <p className="apoio">De 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial (como ! @ # $). Não pode conter o CPF.</p>
        {diferentes && <p className="erro">A confirmação não confere com a nova senha.</p>}
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="secundario" disabled={!senha || !confirmacao || diferentes}>
          Redefinir senha
        </button>
      </form>
      {confirmando && (
        <Modal titulo="Redefinir senha" aoFechar={() => setConfirmando(false)}>
          <p>
            Redefinir a senha de <strong>{nome}</strong>? A senha atual será substituída, todos os dispositivos serão desconectados e a pessoa precisará entrar de novo com a nova senha.
          </p>
          <button type="button" className="principal" disabled={ocupado} onClick={() => void redefinir()}>
            {ocupado ? "Redefinindo…" : "Confirmar"}
          </button>
          <button type="button" className="secundario" onClick={() => setConfirmando(false)}>
            Cancelar
          </button>
        </Modal>
      )}
    </section>
  );
}
