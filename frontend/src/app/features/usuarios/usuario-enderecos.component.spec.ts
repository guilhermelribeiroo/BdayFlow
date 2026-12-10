import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ConfirmationService, MessageService } from 'primeng/api';
import { of } from 'rxjs';
import { UsuarioService } from '../../core/services/usuario.service';
import { UsuarioEnderecosComponent } from './usuario-enderecos.component';

describe('UsuarioEnderecosComponent', () => {
  let fixture: ComponentFixture<UsuarioEnderecosComponent>;
  const api = {
    adicionarEndereco: jest.fn().mockReturnValue(of({})),
    atualizarEndereco: jest.fn().mockReturnValue(of({})),
    removerEndereco: jest.fn().mockReturnValue(of(void 0)),
  };

  beforeEach(() => {
    api.adicionarEndereco.mockClear();
    api.atualizarEndereco.mockClear();
    api.removerEndereco.mockClear();
    TestBed.configureTestingModule({
      imports: [UsuarioEnderecosComponent],
      providers: [
        ConfirmationService,
        MessageService,
        { provide: UsuarioService, useValue: api },
      ],
    });
    fixture = TestBed.createComponent(UsuarioEnderecosComponent);
    fixture.componentRef.setInput('usuarioId', 7);
    fixture.componentRef.setInput('enderecos', []);
    fixture.detectChanges();
  });

  it('salva um endereço e comunica ao componente coordenador que a lista precisa ser atualizada', () => {
    const alterado = jest.fn();
    fixture.componentInstance.enderecosAlterados.subscribe(alterado);
    fixture.componentInstance.formulario.setValue({
      cep: '89010000',
      logradouro: 'Rua A',
      numero: '10',
      complemento: '',
      bairro: 'Centro',
      cidade: 'Blumenau',
      uf: 'SC',
      principal: true,
    });

    fixture.componentInstance.salvarEndereco();

    expect(api.adicionarEndereco).toHaveBeenCalledWith(7, {
      cep: '89010000',
      logradouro: 'Rua A',
      numero: '10',
      complemento: null,
      bairro: 'Centro',
      cidade: 'Blumenau',
      uf: 'SC',
      principal: true,
    });
    expect(alterado).toHaveBeenCalledTimes(1);
    expect(fixture.componentInstance.salvando()).toBe(false);
  });
});
