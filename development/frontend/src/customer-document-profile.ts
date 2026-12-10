import { ApiError, type RackClickApi } from './api.ts';

export type CustomerDocumentProfile = {
  technician: string;
  projectTitle: string;
  notes: string;
  logoPngBase64: string | null;
};
export const documentLogoMaxBytes = 128 * 1024;
const permittedChunks = new Set(['IHDR','PLTE','tRNS','sRGB','gAMA','pHYs','IDAT','IEND']);
const profileFields = ['technician','projectTitle','notes','logoPngBase64'] as const;
const uuid = (value: string) => /^[\da-f]{8}(-[\da-f]{4}){3}-[\da-f]{12}$/i.test(value);

// Bound allocations and check PNG framing before using a server-approved image
// or offering a selected file for upload. The server verifies the raster itself.
export function validDocumentLogo(value: unknown): value is string {
  if (typeof value !== 'string' || value.length > 4 * Math.ceil(documentLogoMaxBytes / 3)) return false;
  let binary: string;
  try { binary = atob(value); } catch { return false; }
  if (binary.length < 57 || binary.length > documentLogoMaxBytes || btoa(binary) !== value
      || !binary.startsWith('\x89PNG\r\n\x1a\n')) return false;
  const bytes = Uint8Array.from(binary, char => char.charCodeAt(0));
  const view = new DataView(bytes.buffer);
  if (view.getUint32(8) !== 13 || binary.slice(12,16) !== 'IHDR') return false;
  const width = view.getUint32(16), height = view.getUint32(20);
  const depth = bytes[24], color = bytes[25];
  if (!width || !height || width > 512 || height > 512 || bytes[26] || bytes[27] || bytes[28]) return false;
  if (!(color === 3 ? [1,2,4,8].includes(depth) : [0,2,4,6].includes(color) && depth === 8)) return false;
  let hasImage = false;
  for (let offset = 33; offset + 12 <= bytes.length;) {
    const length = view.getUint32(offset), type = binary.slice(offset + 4, offset + 8);
    const next = offset + length + 12;
    if (next > bytes.length || !permittedChunks.has(type) || type === 'IHDR') return false;
    if (type === 'IEND') return hasImage && length === 0 && next === bytes.length;
    if (type === 'IDAT' && length) hasImage = true;
    offset = next;
  }
  return false;
}

function validText(value: unknown, limit: number, multiline = false): boolean {
  if (typeof value !== 'string' || value.length > 2 * limit) return false;
  const scalars = Array.from(value);
  if (scalars.length > limit || scalars.some(s=>(s.codePointAt(0)! & 0xffff) >= 0xfffe)) return false;
  // With the u flag paired UTF-16 surrogates form one scalar and do not match.
  return !(multiline ? /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f-\u009f\ud800-\udfff\ufffe\uffff]/u
    : /[\u0000-\u001f\u007f-\u009f\ud800-\udfff\ufffe\uffff]/u).test(value);
}
export function validDocumentProfile(value: unknown): value is CustomerDocumentProfile {
  if (!value || typeof value !== 'object' || Object.keys(value).length !== profileFields.length
      || !profileFields.every(field => Object.hasOwn(value,field))) return false;
  const profile = value as CustomerDocumentProfile;
  return validText(profile.technician,160) && validText(profile.projectTitle,200) && validText(profile.notes,2000,true)
    && (profile.logoPngBase64 === null || validDocumentLogo(profile.logoPngBase64));
}
function pathFor(customerId: string) {
  if (!uuid(customerId)) throw new ApiError(422,'customer_invalid');
  return '/customers/' + customerId + '/document-profile';
}
function snapshot(data: any, etag: string | null, customerId: string, write = false) {
  if (data?.customerId !== customerId || !Number.isSafeInteger(data.revision) || data.revision < 1
      || etag !== '"' + data.revision + '"' || !validDocumentProfile(data.profile)) throw new ApiError(200,'response_invalid',write);
  const utc = (s: unknown) => typeof s === 'string' && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d{1,7})?(Z|\+00:00)$/.test(s) && Number.isFinite(Date.parse(s));
  const absent = data.createdAt === null && data.updatedAt === null;
  if (!(absent && !write || utc(data.createdAt) && utc(data.updatedAt) && Date.parse(data.createdAt) <= Date.parse(data.updatedAt)))
    throw new ApiError(200,'response_invalid',write);
  return data as { customerId: string; revision: number; profile: CustomerDocumentProfile; createdAt: string|null; updatedAt: string|null };
}
export async function loadDocumentProfile(api: RackClickApi, customerId: string, signal?: AbortSignal) {
  const {data,etag} = await api.request(pathFor(customerId),{signal});
  return snapshot(data,etag,customerId);
}
export function prepareDocumentProfile(actorId: string, customerId: string, revision: number, profile: CustomerDocumentProfile) {
  if (!uuid(actorId) || !uuid(customerId) || !Number.isSafeInteger(revision) || revision < 1 || !validDocumentProfile(profile))
    throw new ApiError(422,'document_profile_invalid');
  return Object.freeze({ actorId, customerId, revision, requestId: crypto.randomUUID(), body: JSON.stringify(profile) });
}
export async function saveDocumentProfile(api: RackClickApi, operation: ReturnType<typeof prepareDocumentProfile>) {
  if (!api.csrf || api.actorId !== operation.actorId) throw new ApiError(409,'actor_changed');
  const {data,etag} = await api.request(pathFor(operation.customerId),{
    method:'PUT', headers:{ 'Content-Type':'application/json', 'X-RackClick-CSRF':api.csrf,
      'X-RackClick-Actor':operation.actorId, 'Idempotency-Key':operation.requestId, 'If-Match':'"' + operation.revision + '"' },
    body:operation.body
  });
  const result = snapshot(data,etag,operation.customerId,true);
  const expected = JSON.parse(operation.body);
  if (result.revision !== operation.revision + 1 || !profileFields.every(field => result.profile[field] === expected[field]))
    throw new ApiError(200,'response_invalid',true);
  return result;
}
