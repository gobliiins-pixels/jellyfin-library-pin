(function start(){
const api=window.ApiClient;
if(!api || (typeof api.accessToken==='function' && !api.accessToken())) {setTimeout(start,1000);return;}
if(window.__libraryPinActive)return;
window.__libraryPinActive=true;
const call=(path,data)=>api.ajax({type:data?'POST':'GET',url:api.getUrl('LibraryPin/'+path),data:data?JSON.stringify(data):undefined,contentType:'application/json',dataType:'json'});
let ids=[], grants=new Map(), dialog=null;
const norm=x=>x.replaceAll('-','').toLowerCase();
const protectedId=id=>ids.some(x=>norm(x)===norm(id));
function ask(id,href){
if(dialog)return;
dialog=document.createElement('dialog');dialog.style.cssText='padding:24px;border-radius:12px;background:#222;color:white;z-index:99999';
const form=document.createElement('form'); const label=document.createElement('p');label.textContent='Introduz o PIN da biblioteca';
const input=document.createElement('input');input.type='password';input.inputMode='numeric';input.autocomplete='off';input.required=true;
const button=document.createElement('button');button.textContent='Desbloquear';
const cancel=document.createElement('button');cancel.type='button';cancel.textContent='Cancelar';
const status=document.createElement('p');
function close(){dialog.close();dialog.remove();dialog=null;}
cancel.onclick=close;dialog.oncancel=e=>{e.preventDefault();close();};
form.append(label,input,button,cancel,status);dialog.append(form);document.body.append(dialog);dialog.showModal();input.focus();
form.onsubmit=async e=>{e.preventDefault();try{const r=await call('verify',{pin:input.value});grants.set(norm(id),Date.now()+r.minutes*60000);close();location.href=href;}catch{status.textContent='PIN incorreto ou tentativas excedidas.';input.value='';}};
}
document.addEventListener('click',e=>{
const a=e.target.closest('a[href]');if(!a)return;
let m=a.getAttribute('href').match(/[?&](?:parentId|id)=([a-f0-9-]+)/i);
if(m&&protectedId(m[1])&&(grants.get(norm(m[1]))||0)<Date.now()){
e.preventDefault();e.stopImmediatePropagation();ask(m[1],a.href);
}},true);
function refresh(){call('settings').then(c=>{ids=c.libraryIds||c.LibraryIds||[];}).catch(console.error);}
refresh();
window.addEventListener('hashchange',()=>{if(!dialog)refresh();});
})();
