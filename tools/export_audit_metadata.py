"""Reduce saved audit API response bodies to a finite local evidence record.

No authentication, HTTP, SQL, log parsing, retention deletion or recovery.
Names/action text are deliberately omitted; open the event in the authorized UI.
"""
from __future__ import annotations
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import sys
import uuid

MAX_BYTES=1024*1024
MAX_PAGES=32
class ExportError(ValueError):
    pass

def fail():raise ExportError('audit_export_input_invalid')
def shape(value,keys):
    if not isinstance(value,dict) or set(value)!=set(keys):fail()
def identifier(value):
    if not isinstance(value,str) or len(value)!=36:fail()
    try:parsed=uuid.UUID(value)
    except ValueError:fail()
    if parsed.int==0 or str(parsed)!=value.lower():fail()
    return value
def timestamp(value):
    if not isinstance(value,str) or not re.fullmatch(r'\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,7})?Z',value):fail()
    try:datetime.fromisoformat(value)
    except ValueError:fail()
    return value
def pairs(values):
    result={}
    for key,value in values:
        if key in result:fail()
        result[key]=value
    return result
def read_page(data):
    if len(data)>MAX_BYTES:fail()
    try:
        value=json.loads(data.decode('utf-8-sig'),object_pairs_hook=pairs,parse_constant=lambda _:fail())
        # Reject unpaired escapes even in omitted fields; do not emit their text.
        json.dumps(value,ensure_ascii=False,allow_nan=False).encode('utf-8','strict')
        return value
    except (ValueError,UnicodeError,RecursionError):fail()

def sanitize_pages(pages):
    if not isinstance(pages,list) or not 1<=len(pages)<=MAX_PAGES:fail()
    rows=[];seen=set();revisions=[]
    for page in pages:
        shape(page,('revision','events','nextBeforeId'))
        revision=page['revision']
        if type(revision) is not int or not 0<=revision<=2**63-1:fail()
        events=page['events']
        if not isinstance(events,list) or len(events)>100:fail()
        if page['nextBeforeId'] is not None:
            identifier(page['nextBeforeId'])
            if not events or not isinstance(events[-1],dict) or page['nextBeforeId']!=events[-1].get('id'):fail()
        for event in events:
            shape(event,('id','occurredAt','actor','requestId','action','resourceId'))
            shape(event['actor'],('id','userName'))
            if not isinstance(event['actor']['userName'],str) or not isinstance(event['action'],str):fail()
            event_id=identifier(event['id'])
            if event_id.lower() in seen:fail()
            seen.add(event_id.lower())
            rows.append(dict(id=event_id,occurredAt=timestamp(event['occurredAt']),actorId=identifier(event['actor']['id']),requestId=identifier(event['requestId']),resourceId=identifier(event['resourceId'])))
        revisions.append(revision)
    return dict(format='rackclick-audit-metadata-v1',pageCount=len(pages),systemhausRevisions=revisions,coverage='captured_pages_only',consistentSnapshot=False,events=rows)

def main(argv=None):
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--input',type=Path,action='append',required=True)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args(argv)
    try:
        if not 1<=len(args.input)<=MAX_PAGES:fail()
        pages=[];hashes=[]
        for source in args.input:
            with source.open('rb') as stream:data=stream.read(MAX_BYTES+1)
            pages.append(read_page(data));hashes.append(hashlib.sha256(data).hexdigest())
        value=sanitize_pages(pages)
        value.update(capturedUtc=datetime.now(timezone.utc).isoformat(),inputSha256=hashes,notDatabaseBackup=True,notRestorationInput=True)
        encoded=(json.dumps(value,ensure_ascii=False,indent=2)+'\n').encode('utf-8')
        # Exclusive new output. Never overwrite or remove any existing destination.
        with args.output.open('xb') as stream:stream.write(encoded);stream.flush()
        print(json.dumps(dict(status='exported',events=len(value['events']),pages=len(pages),sha256=hashlib.sha256(encoded).hexdigest(),consistentSnapshot=False)))
        return 0
    except ExportError:
        print(json.dumps(dict(status='rejected',code='audit_export_input_invalid')));return 2
    except FileExistsError:
        print(json.dumps(dict(status='rejected',code='audit_export_destination_exists')));return 2
    except OSError:
        print(json.dumps(dict(status='failed',code='audit_export_io_failed',partialOutputMayExist=True)));return 2

if __name__=='__main__':sys.exit(main())
