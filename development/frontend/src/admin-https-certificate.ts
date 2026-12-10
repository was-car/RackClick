import { ApiError, allows, type RackClickApi, type Session } from './api.ts';

type PublicCertificate = {
  subject: string; issuer: string; notBeforeUtc: string; notAfterUtc: string;
  fingerprintSha256: string; keyAlgorithm: string;
};
type CertificateReport = {origin: string; labOperatorAvailable?: boolean; certificateUploadAvailable?: boolean} & (
  {status: 'http' | 'unavailable'; certificate: null} |
  {status: 'valid' | 'expired' | 'notYetValid'; certificate: PublicCertificate}
);

export function httpsCertificateAllowed(session: Session | null) {
  return allows(session, 'security.manage') && allows(session, 'systemhaus.manage');
}

function isOrigin(value: unknown): boolean {
  if (typeof value !== 'string') return false;
  try {
    const url = new URL(value);
    return ['https:', 'http:'].includes(url.protocol) && url.pathname === '/' &&
      !url.username && !url.password && !url.search && !url.hash;
  } catch { return false; }
}

function utcTime(value: unknown): boolean {
  return typeof value === 'string' && /(?:Z|\+00:00)$/.test(value) && Number.isFinite(Date.parse(value));
}

export async function readHttpsCertificate(api: RackClickApi, actor: string, signal?: AbortSignal): Promise<CertificateReport> {
  if (!actor || api.actorId !== actor) throw new ApiError(409, 'actor_changed');
  const {data} = await api.request('/admin/https-certificate', {signal});
  const cert = data?.certificate;
  if (isOrigin(data?.origin) && (data.labOperatorAvailable === undefined || typeof data.labOperatorAvailable === 'boolean') &&
      (data.certificateUploadAvailable === undefined || typeof data.certificateUploadAvailable === 'boolean')) {
    if (['http', 'unavailable'].includes(data.status) && cert === null) return data;
    if (['valid', 'expired', 'notYetValid'].includes(data.status) && cert &&
        typeof cert.subject === 'string' && typeof cert.issuer === 'string' &&
        utcTime(cert.notBeforeUtc) && utcTime(cert.notAfterUtc) &&
        typeof cert.keyAlgorithm === 'string' && cert.keyAlgorithm.length > 0 &&
        typeof cert.fingerprintSha256 === 'string' && /^[A-F0-9]{64}$/.test(cert.fingerprintSha256)) return data;
  }
  throw new ApiError(200, 'response_invalid');
}

const route = '/admin/https-certificate';
const validPin = (v: unknown): v is string => typeof v === 'string' && /^[a-f0-9]{64}$/i.test(v);
export const validCertificateOperationId = (v: unknown): v is string => typeof v === 'string' && /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(v);
type Preview = {activeSha256: string; candidateSha256: string; expiresUtc: string; subject?: string|null; issuer?: string|null; notBeforeUtc?: string|null};

function requireActor(api: RackClickApi, actor: string) {
  if (!actor || api.actorId !== actor) throw new ApiError(409, 'actor_changed');
  if (!api.csrf) throw new ApiError(401, 'authentication_required');
}

export function validateCertificateFile(file: File | undefined) {
  if (!file || !/\.(pfx|p12)$/i.test(file.name)) throw new ApiError(422,'pfx_file_type');
  if (!file.size || file.size > 1048576) throw new ApiError(422,'pfx_size_invalid');
}

async function postCertificate(api: RackClickApi, actor: string, action: 'preview'|'apply', file: File,
    password: string, extra: Record<string,string>, signal?: AbortSignal) {
  requireActor(api, actor);
  if (typeof location !== 'undefined' && location.protocol !== 'https:') throw new ApiError(403,'https_required');
  validateCertificateFile(file);
  if (!password || password.length > 1024) throw new ApiError(422,'pfx_password_required');
  const csrf = api.csrf;
  const bytes = new Uint8Array(await file.arrayBuffer());
  try {
    requireActor(api, actor);
    if (csrf !== api.csrf) throw new ApiError(409,'actor_changed');
    let binary = '';
    for (let offset=0; offset<bytes.length; offset+=8192) {
      binary += String.fromCharCode(...bytes.subarray(offset,offset+8192));
    }
    return await api.request(route+'/'+action, {method:'POST', signal,
      headers:{'Content-Type':'application/json','X-RackClick-CSRF':csrf,'X-RackClick-Actor':actor},
      body:JSON.stringify({pfxBase64:btoa(binary),password,...extra})});
  } finally { bytes.fill(0); }
}

export async function previewHttpsCertificate(api: RackClickApi, actor: string, file: File, password: string, signal?: AbortSignal): Promise<Preview> {
  const {data} = await postCertificate(api,actor,'preview',file,password,{},signal);
  if (validPin(data?.activeSha256) && validPin(data.candidateSha256) && utcTime(data.expiresUtc) &&
      (data.subject == null || typeof data.subject === 'string') && (data.issuer == null || typeof data.issuer === 'string') &&
      (data.notBeforeUtc == null || utcTime(data.notBeforeUtc))) return data;
  throw new ApiError(200,'response_invalid');
}

export async function applyHttpsCertificate(api: RackClickApi, actor: string, file: File, password: string, preview: Preview,
    accountPassword: string, operationId: string, signal?: AbortSignal) {
  if (!accountPassword || !validCertificateOperationId(operationId) || !validPin(preview?.activeSha256) || !validPin(preview.candidateSha256))
    throw new ApiError(422,'certificate_apply_invalid');
  const {data,status} = await postCertificate(api,actor,'apply',file,password,{
    expectedActiveSha256:preview.activeSha256,expectedCandidateSha256:preview.candidateSha256,accountPassword,operationId},signal);
  if (status !== 202 || data?.operationId !== operationId || data.status !== 'pending') throw new ApiError(status,'response_invalid',true);
}

export async function readCertificateOperation(api: RackClickApi, actor: string, operationId: string, candidate: string, signal?: AbortSignal) {
  requireActor(api,actor);
  if (!validCertificateOperationId(operationId) || !validPin(candidate)) throw new ApiError(422,'certificate_apply_invalid');
  const {data} = await api.request(route+'/operations/'+operationId,{signal});
  if (data?.operationId === operationId) {
    if (data.status === 'pending' && data.code == null && data.activeSha256 == null) return data;
    if (data.status === 'failed' && typeof data.code === 'string' && (data.activeSha256 === null || validPin(data.activeSha256))) return data;
    if (data.status === 'applied' && data.code === 'https_verified' && validPin(data.activeSha256) &&
        data.activeSha256.toLowerCase() === candidate.toLowerCase()) return data;
  }
  throw new ApiError(200,'response_invalid',true);
}
