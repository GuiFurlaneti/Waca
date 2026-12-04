/** Tela inicial pública, antes do login. */
export function BoasVindas({ aviso }: { aviso?: string | null }) {
  return (
    <main className="pagina estreita">
      <img className="logo grande" src="/waca-horizontal-preta.svg" alt="Waca" />
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <h1>Vaquinhas sem confusão</h1>
      <p className="apoio">
        O Waca reúne em um só lugar quem entrou, quanto cada pessoa combinou, quem já pagou e o que já foi conferido.
      </p>
      <ul className="pontos">
        <li>Convite individual, com a cota de cada pessoa.</li>
        <li>Cada participante vê só os próprios valores.</li>
        <li>Só conta como arrecadado o que o organizador confirmou.</li>
      </ul>
      <a className="botao principal" href="#/entrar">
        Entrar
      </a>
      <p className="apoio centro">Acesso fechado: entre com o CPF e a senha que o administrador cadastrou.</p>
    </main>
  );
}
