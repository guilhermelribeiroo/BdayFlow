import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MessageService } from 'primeng/api';
import { erroInterceptor } from './erro.interceptor';

describe('erroInterceptor', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  const toast = { add: jest.fn() };

  beforeEach(() => {
    toast.add.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: MessageService, useValue: toast },
        provideHttpClient(withInterceptors([erroInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
  });

  afterEach(() => ctrl.verify());

  it('não exibe toast para 409 com errors de campo', () => {
    http.post('/api/v1/usuarios', {}).subscribe({ error: () => {} });

    ctrl.expectOne('/api/v1/usuarios').flush(
      {
        status: 409,
        title: 'Conflito',
        errors: { email: ['Já existe um usuário cadastrado com este e-mail.'] },
      },
      { status: 409, statusText: 'Conflict' },
    );

    expect(toast.add).not.toHaveBeenCalled();
  });

  it('exibe toast de erro inesperado para 500', () => {
    http.get('/api/v1/usuarios').subscribe({ error: () => {} });

    ctrl.expectOne('/api/v1/usuarios').flush(
      { status: 500, title: 'Erro interno' },
      { status: 500, statusText: 'Internal Server Error' },
    );

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({
      severity: 'error',
      summary: 'Erro inesperado',
    }));
  });
});
