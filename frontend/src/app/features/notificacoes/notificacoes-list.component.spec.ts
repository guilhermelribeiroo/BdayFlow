import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MessageService } from 'primeng/api';
import { of } from 'rxjs';
import { NotificacaoService } from '../../core/services/notificacao.service';
import { NotificacoesListComponent } from './notificacoes-list.component';

describe('NotificacoesListComponent', () => {
  let fixture: ComponentFixture<NotificacoesListComponent>;
  const api = {
    listar: jest.fn().mockReturnValue(of({
      items: [{
        id: 4,
        usuarioId: 8,
        usuarioNome: 'Grace Hopper',
        email: 'grace@example.com',
        ano: 2026,
        dataReferencia: '2026-12-09',
        status: 'Falha',
        tentativas: 2,
        dataEnvio: null,
        erro: 'Servidor de e-mail indisponível',
      }],
      pagina: 1,
      tamanhoPagina: 10,
      total: 1,
    })),
    executarRotina: jest.fn().mockReturnValue(of(void 0)),
  };
  const toast = { add: jest.fn() };

  beforeEach(() => {
    api.listar.mockClear();
    api.executarRotina.mockClear();
    toast.add.mockClear();
    TestBed.configureTestingModule({
      imports: [NotificacoesListComponent],
      providers: [
        { provide: NotificacaoService, useValue: api },
        { provide: MessageService, useValue: toast },
      ],
    });
    fixture = TestBed.createComponent(NotificacoesListComponent);
    fixture.detectChanges();
    api.listar.mockClear();
  });

  it('aplica data e status aos filtros, renderizando o histórico correspondente', () => {
    const component = fixture.componentInstance;
    component.data = new Date(2026, 11, 9);
    component.status = 'Falha';
    component.recarregar();
    fixture.detectChanges();

    expect(api.listar).toHaveBeenCalledWith({
      data: '2026-12-09',
      status: 'Falha',
      pagina: 1,
      tamanhoPagina: 10,
    });
    expect(fixture.nativeElement.textContent).toContain('Grace Hopper');
    expect(fixture.nativeElement.textContent).toContain('Servidor de e-mail indisponível');
  });

  it('executa a rotina para a data selecionada e informa que foi enfileirada', () => {
    const component = fixture.componentInstance;
    component.data = new Date(2026, 11, 9);

    component.executar();

    expect(api.executarRotina).toHaveBeenCalledWith('2026-12-09');
    expect(component.executando()).toBe(false);
    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({
      severity: 'success',
      summary: 'Rotina enviada para a fila',
    }));
  });
});
