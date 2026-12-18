import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { CRIAR_CONEXAO } from './conexao';
import { ConexaoFalsa } from './conexao-falsa';
import { ESPERA_PARA_RECONECTAR, ProgressoAoVivo } from './progresso-ao-vivo';

describe('progresso ao vivo', () => {
  let conexao: ConexaoFalsa;
  let progresso: ProgressoAoVivo;
  const sincronizou = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers();
    sincronizou.mockReset();
    conexao = new ConexaoFalsa();
    TestBed.configureTestingModule({
      providers: [
        ProgressoAoVivo,
        provideHttpClient(),
        { provide: CRIAR_CONEXAO, useValue: () => conexao },
      ],
    });
    progresso = TestBed.inject(ProgressoAoVivo);
    progresso.sincronizar.subscribe(sincronizou);
  });

  afterEach(() => vi.useRealTimers());

  it('entra no grupo do evento e repassa as mensagens', async () => {
    const recebidas = vi.fn();
    progresso.mensagens.subscribe(recebidas);

    await progresso.ligar('e1');
    conexao.receber('ProgressoAtualizado', { foto: {}, resumo: {} });

    expect(conexao.chamadas).toEqual([['EntrarNoEvento', 'e1']]);
    expect(progresso.conectado()).toBe(true);
    expect(recebidas).toHaveBeenCalledOnce();
  });

  it('volta ao grupo ao reconectar e pede para sincronizar', async () => {
    await progresso.ligar('e1');

    conexao.simularReconexao();
    await vi.advanceTimersByTimeAsync(0);

    expect(conexao.chamadas).toHaveLength(2);
    expect(sincronizou).toHaveBeenCalledTimes(2);
  });

  it('tenta de novo quando a conexão fecha ou não abre', async () => {
    conexao.falharAoIniciar = true;
    await progresso.ligar('e1');
    expect(progresso.conectado()).toBe(false);

    conexao.falharAoIniciar = false;
    await vi.advanceTimersByTimeAsync(ESPERA_PARA_RECONECTAR);
    expect(progresso.conectado()).toBe(true);

    conexao.simularQueda();
    expect(progresso.conectado()).toBe(false);
    await vi.advanceTimersByTimeAsync(ESPERA_PARA_RECONECTAR);
    expect(conexao.inicios).toBe(3);
  });

  it('se só a entrada no grupo falhar, tenta de novo sem reiniciar a conexão aberta', async () => {
    conexao.falhasAoEntrar = 1;
    await progresso.ligar('e1');
    expect(progresso.conectado()).toBe(false);
    expect(sincronizou).not.toHaveBeenCalled();

    await vi.advanceTimersByTimeAsync(ESPERA_PARA_RECONECTAR);

    expect(progresso.conectado()).toBe(true);
    expect(conexao.inicios).toBe(1);
    expect(conexao.chamadas).toHaveLength(2);
    expect(sincronizou).toHaveBeenCalledOnce();
  });

  it('se a volta ao grupo falhar depois de reconectar, tenta de novo', async () => {
    await progresso.ligar('e1');

    conexao.falhasAoEntrar = 1;
    conexao.simularReconexao();
    await vi.advanceTimersByTimeAsync(0);
    expect(progresso.conectado()).toBe(false);

    await vi.advanceTimersByTimeAsync(ESPERA_PARA_RECONECTAR);
    expect(progresso.conectado()).toBe(true);
    expect(conexao.chamadas).toHaveLength(3);
  });

  it('ao sair da tela fecha a conexão e não reconecta', async () => {
    await progresso.ligar('e1');

    progresso.ngOnDestroy();
    await vi.advanceTimersByTimeAsync(ESPERA_PARA_RECONECTAR * 2);

    expect(conexao.parada).toBe(true);
    expect(conexao.inicios).toBe(1);
  });
});
