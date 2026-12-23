import { describe, expect, it, vi } from 'vitest';
import { readApi } from './http-response';
import { InspectionError } from './inspection-client';
const error = (s:number,e:Record<string,string[]>,m:string) => new InspectionError(s,e,m);
describe('safe API replies', () => {
  it('handles a non-JSON 503 without exposing proxy HTML', async () => {
    const response={status:503,ok:false,json:async()=>{throw new Error('<private proxy body>');}} as unknown as Response;
    await expect(readApi(response,error)).rejects.toMatchObject({status:503,errors:{}});
    await expect(readApi(response,error)).rejects.not.toThrow('private proxy');
  });
  it('signals expired session and validates field error shapes', async () => {
    const expired=vi.fn();window.addEventListener('session-expired',expired);
    try{await expect(readApi({status:401,ok:false,json:async()=>({title:'Ingresá otra vez',errors:{vin:['Dato requerido'],bad:'untyped'}})} as Response,error)).rejects.toMatchObject({status:401,errors:{vin:['Dato requerido']}});expect(expired).toHaveBeenCalledOnce();}
    finally{window.removeEventListener('session-expired',expired);}
  });
});
