import { criarFormDadosPessoais, criarFormEndereco, mensagemErro } from './validators';

const diasAtras = (anos: number, dias = 0) => {
  const d = new Date();
  d.setHours(0, 0, 0, 0); // o datepicker devolve datas à meia-noite
  d.setFullYear(d.getFullYear() - anos);
  d.setDate(d.getDate() + dias);
  return d;
};

describe('Formulário de dados pessoais', () => {
  const valido = () => ({
    nome: 'Ana', sobrenome: 'Silva', email: 'ana@exemplo.com', genero: 'Feminino' as const, dataNascimento: diasAtras(30),
  });

  it('é válido com todos os campos corretos', () => {
    const f = criarFormDadosPessoais();
    f.setValue(valido());
    expect(f.valid).toBe(true);
  });

  it('é inválido (botão "Próximo" desabilitado) com campos obrigatórios vazios', () => {
    const f = criarFormDadosPessoais();
    expect(f.invalid).toBe(true);
    expect(Object.values(f.controls).every((c) => c.errors?.['required'])).toBe(true);
  });

  it('rejeita e-mail mal formatado', () => {
    const f = criarFormDadosPessoais();
    f.setValue({ ...valido(), email: 'ana@' });
    expect(f.controls.email.errors).toHaveProperty('email');
  });

  it('rejeita nome e sobrenome compostos apenas por espaços', () => {
    const f = criarFormDadosPessoais();
    f.setValue({ ...valido(), nome: '   ', sobrenome: '\t ' });
    expect(f.controls.nome.errors).toHaveProperty('somenteEspacos');
    expect(f.controls.sobrenome.errors).toHaveProperty('somenteEspacos');
    f.controls.nome.markAsTouched();
    expect(mensagemErro(f.controls.nome)).toBe('Não pode conter apenas espaços.');
  });

  it('rejeita data de nascimento futura', () => {
    const f = criarFormDadosPessoais();
    const amanha = new Date();
    amanha.setDate(amanha.getDate() + 1);
    f.controls.dataNascimento.setValue(amanha);
    expect(f.controls.dataNascimento.errors).toHaveProperty('dataFutura');
  });

  it('rejeita menor de 16 anos e aceita quem completa 16 hoje', () => {
    const f = criarFormDadosPessoais();
    f.controls.dataNascimento.setValue(diasAtras(16, 1));
    expect(f.controls.dataNascimento.errors).toHaveProperty('idadeMinima');
    f.controls.dataNascimento.setValue(diasAtras(16));
    expect(f.controls.dataNascimento.valid).toBe(true);
  });

  it('só exibe mensagem após o campo ser tocado', () => {
    const f = criarFormDadosPessoais();
    expect(mensagemErro(f.controls.nome)).toBeNull();
    f.controls.nome.markAsTouched();
    expect(mensagemErro(f.controls.nome)).toBe('Campo obrigatório.');
  });
});

describe('Formulário de endereço', () => {
  const valido = {
    cep: '89010000', logradouro: 'Rua A', numero: '100', complemento: '', bairro: 'Centro', cidade: 'Blumenau', uf: 'SC', principal: true,
  };

  it('é válido com dados corretos', () => {
    const f = criarFormEndereco();
    f.setValue(valido);
    expect(f.valid).toBe(true);
  });

  it('número aceita somente dígitos', () => {
    const f = criarFormEndereco();
    f.patchValue({ numero: '12A' });
    expect(f.controls.numero.errors).toHaveProperty('somenteDigitos');
    f.patchValue({ numero: '12' });
    expect(f.controls.numero.valid).toBe(true);
  });

  it('CEP exige 8 dígitos', () => {
    const f = criarFormEndereco();
    f.patchValue({ cep: '8901000' });
    expect(f.controls.cep.errors).toHaveProperty('cep');
  });

  it('complemento é opcional', () => {
    const f = criarFormEndereco();
    f.setValue({ ...valido, complemento: '' });
    expect(f.controls.complemento.valid).toBe(true);
  });
});
