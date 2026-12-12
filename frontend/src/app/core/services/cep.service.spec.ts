import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ResultadoCep } from '../models/api.models';
import { CepService, CEP_URL } from './cep.service';

describe('CepService', () => {
  let service: CepService;
  let http: HttpTestingController;
  const url = `${CEP_URL}/89010000`;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CepService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const buscar = (cep = '89010-000') => {
    let resultado!: ResultadoCep;
    service.buscar(cep).subscribe((r) => (resultado = r));
    return () => resultado;
  };

  it('retorna o endereço quando o backend encontra o CEP', () => {
    const r = buscar();
    http.expectOne(url).flush({ cep: '89010000', logradouro: 'Rua XV de Novembro', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC' });
    expect(r()).toEqual({ status: 'ok', logradouro: 'Rua XV de Novembro', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC' });
  });

  it('retorna "nao-encontrado" quando o backend responde 404', () => {
    const r = buscar();
    http.expectOne(url).flush({ status: 404, title: 'Recurso não encontrado', detail: 'CEP não encontrado.' }, { status: 404, statusText: 'Not Found' });
    expect(r().status).toBe('nao-encontrado');
  });

  it('retorna "erro" em falha do backend/provedor (502)', () => {
    const r = buscar();
    http.expectOne(url).flush({ status: 502, title: 'Falha no gateway' }, { status: 502, statusText: 'Bad Gateway' });
    expect(r().status).toBe('erro');
  });

  it('retorna "erro" em falha de rede', () => {
    const r = buscar();
    http.expectOne(url).error(new ProgressEvent('error'));
    expect(r().status).toBe('erro');
  });

  it('chama o backend a cada busca; o cache conclusivo fica no servidor', () => {
    buscar();
    http.expectOne(url).flush({ cep: '89010000', logradouro: 'A', bairro: 'B', cidade: 'C', uf: 'SC' });

    const r2 = buscar('89010000');
    http.expectOne(url).flush({ cep: '89010000', logradouro: 'A', bairro: 'B', cidade: 'C', uf: 'SC' });
    expect(r2().status).toBe('ok');
  });

  it('não consulta CEP com menos de 8 dígitos', () => {
    const r = buscar('8901');
    http.expectNone(() => true);
    expect(r().status).toBe('nao-encontrado');
  });
});
