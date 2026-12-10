import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { ResultadoCep } from '../core/models/api.models';
import { CepService } from '../core/services/cep.service';
import { criarFormEndereco } from '../core/utils/validators';
import { EnderecoFormComponent } from './endereco-form.component';

describe('EnderecoFormComponent (consulta de CEP)', () => {
  let fixture: ComponentFixture<EnderecoFormComponent>;
  let form: ReturnType<typeof criarFormEndereco>;
  const buscar = jest.fn<ReturnType<CepService['buscar']>, [string]>();

  beforeEach(() => {
    buscar.mockReset();
    TestBed.configureTestingModule({
      imports: [EnderecoFormComponent],
      providers: [{ provide: CepService, useValue: { buscar } }],
    });
    fixture = TestBed.createComponent(EnderecoFormComponent);
    form = criarFormEndereco();
    fixture.componentRef.setInput('form', form);
    fixture.detectChanges();
  });

  const responder = (r: ResultadoCep) => buscar.mockReturnValue(of(r));

  it('preenche logradouro, bairro, cidade e UF quando o CEP existe', () => {
    responder({ status: 'ok', logradouro: 'Rua A', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC' });
    form.controls.cep.setValue('89010000');
    expect(form.value).toMatchObject({ logradouro: 'Rua A', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC' });
  });

  it('CEP inexistente avisa o usuário e NÃO apaga o que já foi digitado', () => {
    responder({ status: 'nao-encontrado' });
    form.patchValue({ logradouro: 'Digitado à mão', cidade: 'Minha cidade' });
    form.controls.cep.setValue('00000000');
    fixture.detectChanges();
    expect(form.value.logradouro).toBe('Digitado à mão');
    expect(form.value.cidade).toBe('Minha cidade');
    expect(fixture.nativeElement.textContent).toContain('CEP não encontrado');
  });

  it('falha de comunicação é diferenciada e permite preenchimento manual', () => {
    responder({ status: 'erro' });
    form.controls.cep.setValue('89010000');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Não foi possível consultar o CEP');
    expect(form.controls.logradouro.enabled).toBe(true);
  });

  it('não repete a consulta para o mesmo CEP nem consulta com CEP incompleto', () => {
    responder({ status: 'nao-encontrado' });
    form.controls.cep.setValue('8901');
    expect(buscar).not.toHaveBeenCalled();
    form.controls.cep.setValue('89010000');
    form.controls.cep.setValue('89010000');
    expect(buscar).toHaveBeenCalledTimes(1);
  });

  it('cancela a consulta pendente se o CEP ficar incompleto', () => {
    const pendente = new Subject<ResultadoCep>();
    buscar.mockReturnValue(pendente);

    form.controls.cep.setValue('89010000');
    expect(fixture.componentInstance.consultando()).toBe(true);

    form.controls.cep.setValue('8901000');
    pendente.next({ status: 'ok', logradouro: 'Rua antiga', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC' });
    fixture.detectChanges();

    expect(fixture.componentInstance.consultando()).toBe(false);
    expect(form.controls.logradouro.value).toBe('');
  });
});
