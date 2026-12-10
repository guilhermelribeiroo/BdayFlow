import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { of } from 'rxjs';
import { UsuarioService } from '../../core/services/usuario.service';
import { UsuariosListComponent } from './usuarios-list.component';

describe('UsuariosListComponent', () => {
  let fixture: ComponentFixture<UsuariosListComponent>;
  const api = {
    listar: jest.fn().mockReturnValue(of({
      items: [{
        id: 12,
        nome: 'Ada',
        sobrenome: 'Lovelace',
        email: 'ada@example.com',
        genero: 'Feminino',
        dataNascimento: '1815-12-10',
      }],
      pagina: 1,
      tamanhoPagina: 10,
      total: 1,
    })),
    remover: jest.fn().mockReturnValue(of(void 0)),
  };

  beforeEach(() => {
    api.listar.mockClear();
    api.remover.mockClear();
    TestBed.configureTestingModule({
      imports: [UsuariosListComponent],
      providers: [
        provideRouter([]),
        ConfirmationService,
        MessageService,
        { provide: UsuarioService, useValue: api },
      ],
    });
    fixture = TestBed.createComponent(UsuariosListComponent);
    fixture.detectChanges();
    api.listar.mockClear();
  });

  it('aplica filtros após a pausa de digitação e mostra os resultados', fakeAsync(() => {
    fixture.componentInstance.filtros.controls.nome.setValue('Ada');
    fixture.componentInstance.filtros.controls.email.setValue('ada@example.com');

    tick(350);
    fixture.detectChanges();

    expect(api.listar).toHaveBeenCalledTimes(1);
    expect(api.listar).toHaveBeenCalledWith(expect.objectContaining({
      nome: 'Ada',
      email: 'ada@example.com',
      pagina: 1,
      tamanhoPagina: 10,
    }));
    expect(fixture.nativeElement.textContent).toContain('Ada Lovelace');
    expect(fixture.nativeElement.textContent).toContain('ada@example.com');
  }));

  it('carrega a página e o tamanho selecionados', () => {
    fixture.componentInstance.aoPaginar({ first: 25, rows: 25 });

    expect(api.listar).toHaveBeenCalledWith(expect.objectContaining({
      pagina: 2,
      tamanhoPagina: 25,
    }));
    expect(fixture.componentInstance.primeiro()).toBe(25);
    expect(fixture.componentInstance.tamanho()).toBe(25);
  });
});
