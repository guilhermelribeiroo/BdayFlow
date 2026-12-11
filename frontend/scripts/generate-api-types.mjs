// Gera src/app/core/models/api.generated.ts a partir do snapshot OpenAPI versionado
// (openapi/v1.json) — ou diretamente de uma API em execução com --url.
//
// Escopo deliberado: apenas schemas de componentes + lista de rotas/operações com
// parâmetros. Não gera cliente HTTP. Construções fora do subconjunto suportado
// (allOf/anyOf/discriminação etc.) falham alto em vez de gerar tipo errado.
//
// Por que não usar openapi-typescript: a linha 7.x (última verificada: 7.13.0)
// declara peer `typescript: ^5.x`, enquanto o Angular 22 exige `>=6.0 <6.1` no
// frontend. Adotá-la exigiria downgrade incompatível com o Angular (ou override
// de peer não suportado). Reavaliar quando a lib suportar TS 6; mesmo lá, a
// normalização de inteiros abaixo continua necessária.
//
// Regra específica: o Microsoft.AspNetCore.OpenApi emite inteiros como
// type: ["integer", "string"] (precisão JS); esta API serializa números JSON e o
// frontend os consome como number, então o gerador emite `number` nesses casos.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const frontendRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const urlIndex = args.indexOf('--url');
const snapshotPath = join(frontendRoot, 'openapi', 'v1.json');
const outputPath = join(frontendRoot, 'src', 'app', 'core', 'models', 'api.generated.ts');

let doc;
if (urlIndex >= 0) {
  const url = args[urlIndex + 1];
  if (!url) throw new Error('--url requer um endereço (ex.: http://localhost:8080/openapi/v1.json)');
  doc = await (await fetch(url)).json();
  writeFileSync(snapshotPath, JSON.stringify(doc, null, 2) + '\n', 'utf8');
} else {
  doc = JSON.parse(readFileSync(snapshotPath, 'utf8'));
}

const refName = (ref) => {
  const match = /^#\/components\/schemas\/(.+)$/.exec(ref ?? '');
  if (!match) throw new Error(`$ref não suportado (esperado #/components/schemas/...): ${ref}`);
  return match[1];
};

function tsType(schema, indent) {
  if (schema === null || typeof schema !== 'object') throw new Error(`Schema inválido: ${JSON.stringify(schema)}`);
  if (schema.$ref) return `ApiSchemas[${JSON.stringify(refName(schema.$ref))}]`;
  if (Array.isArray(schema.enum)) {
    return schema.enum.map((v) => JSON.stringify(v)).join(' | ');
  }
  if (schema.oneOf) {
    // Único padrão usado pela API hoje: corpo anulável ({ type: "null" } | $ref).
    const nonNull = schema.oneOf.filter((s) => s.type !== 'null');
    if (schema.oneOf.length === 2 && nonNull.length === 1) return `${tsType(nonNull[0], indent)} | null`;
    throw new Error(`oneOf não suportado (apenas tipo anulável): ${JSON.stringify(schema.oneOf)}`);
  }
  if (schema.anyOf || schema.allOf) {
    throw new Error(`anyOf/allOf não suportados pelo gerador: ${JSON.stringify(schema)}`);
  }

  const types = Array.isArray(schema.type) ? schema.type : schema.type ? [schema.type] : [];
  // Inteiro do Microsoft.AspNetCore.OpenApi: ["integer", "string"] (com pattern) -> number.
  if (types.includes('integer') && types.includes('string')) {
    return types.includes('null') ? 'number | null' : 'number';
  }
  if (types.length > 1) {
    const mapped = types.map((t) => unico(t, schema, indent));
    return [...new Set(mapped)].join(' | ');
  }
  if (types.length === 1) {
    return unico(types[0], schema, indent);
  }
  if (schema.properties || schema.additionalProperties) return objectType(schema, indent);
  throw new Error(`Schema sem tipo suportado: ${JSON.stringify(schema)}`);
}

function unico(type, schema, indent) {
  if (type === 'array') return `Array<${tsType(schema.items, indent)}>`;
  if (type === 'object') return objectType(schema, indent);
  return primitivo(type);
}

function primitivo(type) {
  switch (type) {
    case 'null': return 'null';
    case 'string': return 'string';
    case 'integer':
    case 'number': return 'number';
    case 'boolean': return 'boolean';
    default: throw new Error(`Tipo OpenAPI não suportado: ${type}`);
  }
}

function objectType(schema, indent) {
  const props = schema.properties ?? {};
  const names = Object.keys(props);
  if (names.length === 0) {
    if (schema.additionalProperties && typeof schema.additionalProperties === 'object') {
      return `Record<string, ${tsType(schema.additionalProperties, indent)}>`;
    }
    return 'Record<string, unknown>';
  }
  const required = new Set(schema.required ?? []);
  const inner = indent + '  ';
  const lines = names.map(
    (name) => `${inner}${JSON.stringify(name)}${required.has(name) ? '' : '?'}: ${tsType(props[name], inner)};`,
  );
  return `{\n${lines.join('\n')}\n${indent}}`;
}

function parametersType(params, where, indent) {
  const list = (params ?? []).filter((p) => p.in === where);
  if (list.length === 0) return 'Record<never, never>';
  const toKey = (name) => (where === 'query' ? name.charAt(0).toLowerCase() + name.slice(1) : name);
  const inner = indent + '  ';
  const lines = list.map(
    (p) => `${inner}${JSON.stringify(toKey(p.name))}${p.required ? '' : '?'}: ${tsType(p.schema, inner)};`,
  );
  return `{\n${lines.join('\n')}\n${indent}}`;
}

const schemas = doc.components?.schemas ?? {};
const schemaLines = Object.keys(schemas)
  .sort()
  .map((name) => `  ${JSON.stringify(name)}: ${tsType(schemas[name], '  ')};`);

const pathLines = [];
for (const path of Object.keys(doc.paths ?? {}).sort()) {
  const ops = [];
  for (const method of Object.keys(doc.paths[path]).sort()) {
    const op = doc.paths[path][method];
    ops.push(
      `    ${JSON.stringify(method)}: {\n` +
      `      parameters: {\n` +
      `        query: ${parametersType(op.parameters, 'query', '        ')};\n` +
      `        path: ${parametersType(op.parameters, 'path', '        ')};\n` +
      `      };\n` +
      `    };`,
    );
  }
  pathLines.push(`  ${JSON.stringify(path)}: {\n${ops.join('\n')}\n  };`);
}

mkdirSync(dirname(outputPath), { recursive: true });
writeFileSync(
  outputPath,
  [
    '// GERADO por scripts/generate-api-types.mjs a partir de openapi/v1.json — NÃO EDITAR À MÃO.',
    '// Para regenerar: API no ar -> node scripts/generate-api-types.mjs --url http://localhost:8080/openapi/v1.json',
    '// (atualiza o snapshot e este arquivo); ou, com o snapshot já atualizado, npm run generate:api.',
    '',
    'export interface ApiSchemas {',
    ...schemaLines,
    '}',
    '',
    'export interface ApiPaths {',
    ...pathLines,
    '}',
    '',
  ].join('\n'),
  'utf8',
);
console.log(`Gerado ${outputPath} (${Object.keys(schemas).length} schemas, ${Object.keys(doc.paths ?? {}).length} rotas)`);
