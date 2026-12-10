import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ResultadoCep } from '../models/api.models';
import { CepService, VIACEP_URL } from './cep.service';

describe('CepService', () => {
  let service: CepService;
  let http: HttpTestingController;
  const url = `${VIACEP_URL}/89010000/json/`;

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

  it('retorna o endereço quando o CEP existe', () => {
    const r = buscar();
    http.expectOne(url).flush({ logradouro: 'Rua XV de Novembro', bairro: 'Centro', localidade: 'Blumenau', uf: 'SC' });
    expect(r()).toEqual({ status: 'ok', logradouro: 'Rua XV de Novembro', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC' });
  });

  it('retorna "nao-encontrado" quando a API responde erro:true (CEP inexistente)', () => {
    const r = buscar();
    http.expectOne(url).flush({ erro: true });
    expect(r().status).toBe('nao-encontrado');
  });

  it('trata HTTP 400 do ViaCEP como CEP inexistente', () => {
    const r = buscar();
    http.expectOne(url).flush('Bad Request', { status: 400, statusText: 'Bad Request' });
    expect(r().status).toBe('nao-encontrado');
  });

  it('retorna "erro" em falha de comunicação (5xx) — diferente de CEP inexistente', () => {
    const r = buscar();
    http.expectOne(url).flush('x', { status: 503, statusText: 'Service Unavailable' });
    expect(r().status).toBe('erro');
  });

  it('retorna "erro" em falha de rede', () => {
    const r = buscar();
    http.expectOne(url).error(new ProgressEvent('error'));
    expect(r().status).toBe('erro');
  });

  it('usa cache: o mesmo CEP não gera nova requisição', () => {
    buscar();
    http.expectOne(url).flush({ logradouro: 'A', bairro: 'B', localidade: 'C', uf: 'SC' });
    const r2 = buscar('89010000');
    http.expectNone(url);
    expect(r2().status).toBe('ok');
  });

  it('não guarda falhas de comunicação em cache (permite tentar de novo)', () => {
    buscar();
    http.expectOne(url).flush('x', { status: 500, statusText: 'err' });
    const r2 = buscar();
    http.expectOne(url).flush({ logradouro: 'A', bairro: 'B', localidade: 'C', uf: 'SC' });
    expect(r2().status).toBe('ok');
  });

  it('não consulta CEP com menos de 8 dígitos', () => {
    const r = buscar('8901');
    http.expectNone(() => true);
    expect(r().status).toBe('nao-encontrado');
  });
});
