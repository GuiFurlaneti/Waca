import { useEffect, useState } from "react";
import {
  alterarCota,
  editarGrupo,
  listarParticipantes,
  obterCabecalho,
  urlDaImagemDoGrupo,
  type CabecalhoDoGrupo as Dados,
  type Participante,
  type TipoDeGrupo,
} from "../api";
import { mensagemDe } from "../mensagens";
import { lerComoBase64 } from "./Arquivo";
import { categoria as dadosDaCategoria, SeletorDeCategoria } from "./Categorias";
import { ModalDeConvite } from "./ConviteDoGrupo";
import { EnvioDeImagem } from "./EnvioDeImagem";
import { ExcluirGrupo } from "./ExcluirGrupo";
import { decimal, moeda, nomeProprio, titulo, valorEmReais } from "./Formato";
import { Icone, IconeDoTipo } from "./Icone";
import { Modal } from "./Modal";
import { Administradores } from "./Administradores";
import { OpcaoDeFaltantes } from "./OpcaoDeFaltantes";
import { Barra, Valor } from "./Movimento";
import { ModalDoResumo } from "./ResumoDaWaquinha";
import { CamposDoPlano, faltaConfirmar, planoInvalido, type Plano } from "./PlanoDaWaquinha";

/**
 * Topo das telas de detalhe, igual para Waquinha e Rats: nome, participantes, papel, menu de ações (edição só para
 * administradores), descrição, capa e, na Waquinha, a arrecadação do grupo. `versao` muda quando algo do grupo muda.
 */
export function CabecalhoDoGrupo({
  tipo,
  id,
  versao,
  aoEditar,
}: {
  tipo: TipoDeGrupo;
  id: string;
  versao: number;
  aoEditar: () => void;
}) {
  const [dados, setDados] = useState<Dados | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [janela, setJanela] = useState<"editar" | "convite" | "resumo" | null>(null);
  const [imagem, setImagem] = useState(() => Date.now());

  const carregar = () =>
    obterCabecalho(tipo, id)
      .then(setDados)
      .catch((f) => setErro(mensagemDe(f)));

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tipo, id, versao]);

  if (!dados) return erro ? <p className="erro">{erro}</p> : <p className="apoio">Carregando…</p>;
  const nome = titulo(dados.nome);
  const acoes: [string, typeof janela][] = [
    ...(dados.souCriador ? ([["Editar grupo", "editar"]] as [string, typeof janela][]) : []),
    ...(tipo === "rats" || dados.souCriador ? ([["Convidar pessoas", "convite"]] as [string, typeof janela][]) : []),
    ...(tipo === "waquinha" ? ([["Resumo da Vaquinha", "resumo"]] as [string, typeof janela][]) : []),
  ];

  return (
    <header className="identidade">
      <div className="identidade-topo">
        <span className="identidade-icone">
          <IconeDoTipo tipo={tipo} />
        </span>
        <div>
          <h1>{nome}</h1>
          <p className="identidade-linha">
            <span>
              {tipo === "rats" ? "Rateio" : "Vaquinha"} · {dados.participantes} {dados.participantes === 1 ? "participante" : "participantes"}
              {dados.categoria ? ` · ${dadosDaCategoria(dados.categoria).nome}` : ""}
            </span>
            <span className="selo-situacao pendente">{dados.souDono ? "Organizador" : dados.souCriador ? "Administrador" : "Participante"}</span>
          </p>
        </div>
        <details className="menu-acoes menu-grupo" onKeyDown={(e) => e.key === "Escape" && (e.currentTarget.open = false)}>
          <summary aria-label={`Ações de ${nome}`}>
            <Icone nome="three-dots" />
          </summary>
          <div>
            {acoes.map(([rotulo, destino]) => (
              <button
                key={rotulo}
                type="button"
                onClick={(e) => {
                  e.currentTarget.closest("details")!.open = false;
                  setJanela(destino);
                }}
              >
                {rotulo}
              </button>
            ))}
          </div>
        </details>
      </div>
      {(tipo === "rats" || dados.souCriador) && (
        <button type="button" className="discreto convidar-pessoas" aria-haspopup="dialog" onClick={() => setJanela("convite")}>
          <Icone nome="share" /> Convidar pessoas
        </button>
      )}
      {dados.descricao && <p className="descricao">{dados.descricao}</p>}
      {dados.temImagem && <img className="capa" src={urlDaImagemDoGrupo(tipo, id, imagem)} alt="" />}
      {tipo === "waquinha" && <Arrecadacao id={id} dados={dados} />}
      {dados.cotaPorParticipante && <p className="apoio">Contribuição por participante: {moeda(dados.cotaPorParticipante)}</p>}
      {janela === "convite" && <ModalDeConvite tipo={tipo} id={id} nome={nome} aoFechar={() => setJanela(null)} />}
      {janela === "resumo" && <ModalDoResumo id={id} dados={dados} imagem={imagem} aoFechar={() => setJanela(null)} />}
      {janela === "editar" && (
        <Modal titulo={tipo === "rats" ? "Editar Rateio" : "Editar Vaquinha"} aoFechar={() => setJanela(null)}>
          <Edicao
            tipo={tipo}
            id={id}
            dados={dados}
            aoCancelar={() => setJanela(null)}
            aoMudarAdministradores={async (continuo) => {
              setJanela(null);
              // Quem deixou de administrar a própria Waquinha vai para a visão de participante.
              if (!continuo && tipo === "waquinha") {
                window.location.hash = `#/participo/${id}`;
                return;
              }
              await carregar();
              aoEditar();
            }}
            aoSalvar={async () => {
              setJanela(null);
              setImagem(Date.now());
              await carregar();
              aoEditar();
            }}
          />
        </Modal>
      )}
    </header>
  );
}

/** Quanto o grupo já juntou em relação à soma das cotas, e o valor estimado quando informado. */
function Arrecadacao({ id, dados }: { id: string; dados: Dados }) {
  const arrecadado = Math.round(Number(dados.arrecadado ?? 0) * 100);
  const combinado = Math.round(Number(dados.total) * 100);
  // Arredonda para baixo: 100% só aparece quando não falta nada.
  const parte = combinado > 0 ? Math.floor((arrecadado * 100) / combinado) : 0;
  const diferenca = moeda((Math.abs(combinado - arrecadado) / 100).toFixed(2));

  return (
    <section className="arrecadacao" aria-label="Arrecadação do grupo">
      <h2>Arrecadação do grupo</h2>
      <div className="arrecadacao-valores">
        <p>
          <span>Arrecadado</span>
          <strong className="grande">
            <Valor chave={`arrecadado-${id}`} texto={moeda(dados.arrecadado ?? "0")} />
          </strong>
        </p>
        <p>
          <span>Total combinado</span>
          <strong>{moeda(dados.total)}</strong>
        </p>
      </div>
      <Barra chave={`arrecadacao-${id}`} valor={Math.min(parte, 100)} rotulo={`${parte}% do total combinado`} />
      <p className="arrecadacao-linha">
        <span>{parte}% do total</span>
        <span>{arrecadado > combinado ? `${diferenca} além do combinado` : `Faltam ${diferenca}`}</span>
      </p>
      {dados.valorProspectado && (
        <p className="arrecadacao-linha estimado">
          <span>Valor estimado</span>
          <strong>{moeda(dados.valorProspectado)}</strong>
        </p>
      )}
      <p className="apoio">Total combinado é a soma das contribuições definidas{dados.valorProspectado ? "; valor estimado é o previsto para o plano" : ""}.</p>
    </section>
  );
}

/** Nada é gravado antes de "Salvar"; fechar ou cancelar descarta tudo. */
function Edicao({
  tipo,
  id,
  dados,
  aoCancelar,
  aoSalvar,
  aoMudarAdministradores,
}: {
  tipo: TipoDeGrupo;
  id: string;
  dados: Dados;
  aoCancelar: () => void;
  aoSalvar: () => Promise<void>;
  aoMudarAdministradores: (continuoAdministrando: boolean) => void;
}) {
  const [exibirFaltantes, setExibirFaltantes] = useState(dados.exibirFaltantes);
  const [nome, setNome] = useState(dados.nome);
  const [descricao, setDescricao] = useState(dados.descricao ?? "");
  const [categoria, setCategoria] = useState(dados.categoria ?? "");
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [remover, setRemover] = useState(false);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [cotas, setCotas] = useState<Record<string, string>>({});
  const [plano, setPlano] = useState<Plano>({
    meta: dados.valorProspectado?.replace(".", ",") ?? "",
    cota: dados.cotaPorParticipante?.replace(".", ",") ?? "",
    previstos: "",
    // O que já está gravado foi confirmado antes; mudar um número pede nova confirmação.
    confirmado: true,
  });
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    if (tipo !== "waquinha") return;
    listarParticipantes(id)
      .then((r) => {
        setParticipantes(r.itens);
        if (r.itens.length > 0) setPlano((p) => ({ ...p, previstos: p.previstos || String(r.itens.length) }));
      })
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, id]);

  async function salvar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    if (!nome.trim()) {
      setErro("Informe o nome.");
      return;
    }
    const mudadas = participantes.filter((p) => cotas[p.id] !== undefined && Number(decimal(cotas[p.id]!)) !== Number(p.cota));
    if (mudadas.some((p) => !(Number(decimal(cotas[p.id]!)) > 0))) {
      setErro("Cada contribuição precisa ser um valor maior que zero.");
      return;
    }
    if (tipo === "waquinha" && (planoInvalido(plano) || faltaConfirmar(plano))) {
      setErro(planoInvalido(plano) ? "Confira o valor estimado e a contribuição." : "Confirme os valores ou ajuste a diferença antes de salvar.");
      return;
    }
    setOcupado(true);
    try {
      // As cotas vão primeiro: são as que podem ser recusadas pela regra (abaixo do que já foi pago).
      for (const p of mudadas) await alterarCota(id, p.id, decimal(cotas[p.id]!));
      await editarGrupo(tipo, id, {
        nome: nome.trim(),
        descricao: descricao.trim(),
        imagem: arquivo ? await lerComoBase64(arquivo) : null,
        removerImagem: remover,
        ...(tipo === "waquinha" ? { valorProspectado: valorEmReais(plano.meta)!, cotaPorParticipante: valorEmReais(plano.cota)!, categoria, exibirFaltantes } : {}),
      });
      await aoSalvar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <form onSubmit={salvar} noValidate>
      <span className="rotulo">Imagem de capa</span>
      <EnvioDeImagem
        rotulo={arquivo ? arquivo.name : dados.temImagem ? "Trocar imagem" : "Escolher imagem"}
        aoRecusar={setErro}
        aoEscolher={(a) => {
          setErro(null);
          setRemover(false);
          setArquivo(a);
        }}
      />
      {(arquivo || dados.temImagem) && (
        <button
          type="button"
          className="secundario"
          onClick={() => {
            if (arquivo) setArquivo(null);
            else setRemover(!remover);
          }}
        >
          <Icone nome={remover ? "arrow-counterclockwise" : "trash"} /> {arquivo ? "Descartar a nova imagem" : remover ? "Manter a imagem atual" : "Remover imagem"}
        </button>
      )}
      {remover && <p className="apoio">A imagem será removida ao salvar.</p>}
      <label htmlFor="g-nome">Nome</label>
      <input id="g-nome" maxLength={80} value={nome} onChange={(e) => setNome(e.target.value)} />
      <label htmlFor="g-descricao">Descrição</label>
      <textarea id="g-descricao" rows={3} maxLength={500} value={descricao} onChange={(e) => setDescricao(e.target.value)} />
      {tipo === "waquinha" && (
        <>
          <SeletorDeCategoria valor={categoria} aoMudar={setCategoria} />
          <p className="apoio">
            {dados.categoria
              ? "Todos os pagamentos desta Vaquinha contam nesta categoria. Mudar não altera valores nem o histórico."
              : "Enquanto não houver categoria, cada pagamento antigo conta na própria. Ao escolher uma, todos passam a contar nela."}
          </p>
          <CamposDoPlano id="g" plano={plano} aoMudar={setPlano} />
          <p className="apoio">Mudar a meta ou a contribuição sugerida não altera as contribuições de quem já participa nem os pagamentos.</p>
          <OpcaoDeFaltantes marcada={exibirFaltantes} aoMudar={setExibirFaltantes} />
        </>
      )}
      {participantes.length > 0 && (
        <fieldset>
          <legend>Contribuições (R$)</legend>
          {participantes.map((p) => (
            <label key={p.id} className="cota-linha">
              <span>{nomeProprio(p.nome)}</span>
              <input inputMode="decimal" value={cotas[p.id] ?? p.cota.replace(".", ",")} onChange={(e) => setCotas({ ...cotas, [p.id]: e.target.value })} />
            </label>
          ))}
        </fieldset>
      )}
      <p className="apoio">Quem pode registrar pagamentos é definido na criação e não muda.</p>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado}>
        {ocupado ? "Salvando…" : "Salvar"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
      <Administradores tipo={tipo} id={id} aoSalvar={aoMudarAdministradores} />
      {dados.souDono && <ExcluirGrupo tipo={tipo} id={id} nome={titulo(dados.nome)} />}
    </form>
  );
}
