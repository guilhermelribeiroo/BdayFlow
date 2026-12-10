import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { of, throwError } from 'rxjs';
import { UsuarioService } from '../../core/services/usuario.service';
import { CepService } from '../../core/services/cep.service';
import { UsuarioFormComponent } from './usuario-form.component';

describe('UsuarioFormComponent', () => {
  let fixture: ComponentFixture<UsuarioFormComponent>;
  const api = {
    obter: jest.fn().mockReturnValue(of({})),
    criar: jest.fn().mockReturnValue(of({})),
    atualizar: jest.fn().mockReturnValue(of({})),
  };
  let router: Router;
  const toast = { add: jest.fn() };

  beforeEach(() => {
    api.obter.mockClear();
    api.criar.mockClear();
    api.atualizar.mockClear();
    toast.add.mockClear();
    TestBed.configureTestingModule({
      imports: [UsuarioFormComponent],
      providers: [
        provideRouter([]),
        ConfirmationService,
        { provide: MessageService, useValue: toast },
        { provide: UsuarioService, useValue: api },
        { provide: CepService, useValue: { buscar: jest.fn().mockReturnValue(of({ status: 'nao-encontrado' })) } },
      ],
    });
    router = TestBed.inject(Router);
    jest.spyOn(router, 'navigate').mockClear();
    fixture = TestBed.createComponent(UsuarioFormComponent);
  });

  it('avança ao endereço, exige endereço válido e só cria após confirmar o resumo', () => {
    fixture.detectChanges();
    const component = fixture.componentInstance;
    component.dados.setValue({
      nome: ' Ada ',
      sobrenome: ' Lovelace ',
      email: 'ada@example.com',
      genero: 'Feminino',
      dataNascimento: new Date(1990, 0, 1),
    });

    component.avancar();
    fixture.detectChanges();

    expect(component.etapa()).toBe(1);
    expect(fixture.nativeElement.textContent).toContain('Salvar');
    expect(api.criar).not.toHaveBeenCalled();

    component.abrirResumo();
    expect(component.resumoVisivel).toBe(false);

    component.endereco.setValue({
      cep: '89010000',
      logradouro: 'Rua A',
      numero: '10',
      complemento: '',
      bairro: 'Centro',
      cidade: 'Blumenau',
      uf: 'SC',
      principal: true,
    });
    component.abrirResumo();
    fixture.detectChanges();

    expect(component.resumoVisivel).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Confirmar cadastro');
    expect(api.criar).not.toHaveBeenCalled();

    component.criar();

    expect(api.criar).toHaveBeenCalledWith({
      nome: 'Ada',
      sobrenome: 'Lovelace',
      email: 'ada@example.com',
      genero: 'Feminino',
      dataNascimento: '1990-01-01',
      enderecos: [{
        cep: '89010000',
        logradouro: 'Rua A',
        numero: '10',
        complemento: null,
        bairro: 'Centro',
        cidade: 'Blumenau',
        uf: 'SC',
        principal: true,
      }],
    });
    expect(router.navigate).toHaveBeenCalledWith(['/usuarios']);
  });

  it('exibe erro 409 de e-mail duplicado no campo correspondente e volta à etapa 1 sem toast', () => {
    api.criar.mockReturnValueOnce(throwError(() => new HttpErrorResponse({
      status: 409,
      error: {
        status: 409,
        title: 'Conflito',
        errors: { email: ['Já existe um usuário cadastrado com este e-mail.'] },
      },
    })));
    fixture.detectChanges();

    const component = fixture.componentInstance;
    component.dados.setValue({
      nome: 'Ada',
      sobrenome: 'Lovelace',
      email: 'ada@example.com',
      genero: 'PrefiroNaoInformar',
      dataNascimento: new Date(1990, 0, 1),
    });
    component.avancar();
    component.endereco.setValue({
      cep: '89010000',
      logradouro: 'Rua A',
      numero: '10',
      complemento: '',
      bairro: 'Centro',
      cidade: 'Blumenau',
      uf: 'SC',
      principal: true,
    });
    component.abrirResumo();

    component.criar();
    fixture.detectChanges();

    expect(component.etapa()).toBe(0);
    expect(component.resumoVisivel).toBe(false);
    expect(component.dados.get('email')?.getError('servidor')).toBe('Já existe um usuário cadastrado com este e-mail.');
    expect(fixture.nativeElement.textContent).toContain('Já existe um usuário cadastrado com este e-mail.');
    expect(toast.add).not.toHaveBeenCalled();
  });
});
