'use strict';
const by=id=>document.getElementById(id);
document.querySelectorAll('form[data-confirm]').forEach(form=>form.onsubmit=e=>{
  if(!confirm(form.dataset.confirm))e.preventDefault();
});
document.querySelectorAll('input[type=file]').forEach(input=>input.onchange=async()=>{
  if(input.files[0])by('csv').value=await input.files[0].text();
});
if(by('quiz')){
  const root=by('quiz'), next=by('next'), notice=by('notice'), options=by('options');
  const fa=x=>x.toLocaleString('fa-IR');
  let tick,advance,busy=false;
  async function send(actionName='state',position=0,choice=''){
    if(busy)return;
    busy=true;
    clearTimeout(advance);clearInterval(tick);
    next.hidden=true;
    options.querySelectorAll('button').forEach(b=>b.disabled=true);
    try{
      const response=await fetch(root.dataset.url,{method:'POST',
        headers:{'X-CSRF':root.querySelector('input').value},
        body:new URLSearchParams({actionName,position,choice}),signal:AbortSignal.timeout(10000)});
      if([400,404].includes(response.status)){
        notice.textContent='نشست معتبر نیست. صفحه را دوباره باز کنید یا با مسئول مسابقه تماس بگیرید.';
        return;
      }
      if(!response.ok)throw Error();
      render(await response.json());
    }catch{
      notice.textContent='ارتباط برقرار نشد. برای بررسی ثبت پاسخ دوباره تلاش کنید. زمان متوقف نمی‌شود.';
      next.textContent='تلاش دوباره';next.hidden=false;
      next.onclick=()=>send(actionName,position,choice);
    }finally{busy=false;}
  }
  function render(d){
    options.replaceChildren();notice.replaceChildren();notice.className='';by('timer').textContent='';
    if(d.mode==='done'){
      by('bar').value=1;by('counter').textContent='پایان مسابقه';
      by('question').textContent='پاسخ‌های شما ثبت شد!';
      const img=document.createElement('img');img.src='/cup.svg';img.width=160;img.alt='';
      options.append(img);
      if(d.score!==undefined){
        const p=document.createElement('h2');
        p.textContent='امتیاز شما '+fa(d.score)+' از '+fa(d.max);
        options.append(p);
        notice.textContent=fa(d.correct)+' درست · '+fa(d.total-d.correct-d.missed)+' نادرست · '+fa(d.missed)+' بی‌پاسخ · '+fa(d.seconds)+' ثانیه';
      }
      return;
    }
    const fb=d.mode==='feedback', pos=d.position;
    by('counter').textContent='سؤال '+fa(pos+(fb?0:1))+' از '+fa(d.total);
    by('question').textContent=d.text;
    d.options.forEach((text,i)=>{
      const b=document.createElement('button'),n=document.createElement('b');
      n.textContent='ابجد'[i];b.className='choice';b.append(n,document.createTextNode(text));
      b.disabled=fb;
      if(fb&&d.correct===i)b.classList.add('good');
      else if(fb&&d.selected===i)b.classList.add(d.correct<0?'saved':'bad');
      b.onclick=()=>send('answer',pos,i);options.append(b);
    });
    if(fb){
      by('bar').value=1;
      notice.className='notice '+d.status;
      notice.textContent=({right:'آفرین! پاسخ درست است.',wrong:'پاسخ شما نادرست است.',timeout:'زمان این سؤال تمام شد.',saved:'ثبت شد.'})[d.status];
      if(d.correct>=0&&d.status!=='right')notice.textContent+=' پاسخ درست: '+d.options[d.correct];
      if(d.note){const p=document.createElement('p');p.textContent=d.note;notice.append(p);}
      next.textContent=pos===d.total?'پایان مسابقه':'سؤال بعدی ←';
      next.hidden=false;next.onclick=()=>send('next',pos);
      if(d.delay)advance=setTimeout(next.onclick,d.delay*1000);
    }else{
      const end=performance.now()+d.remaining;
      function update(){
        const ms=Math.max(0,end-performance.now());
        by('timer').textContent=fa(Math.ceil(ms/1000))+' ثانیه';
        by('timer').className=ms<5000?'error':'';
        by('bar').value=ms/(d.duration*1000);
        if(!ms)send();
      }
      tick=setInterval(update,100);update();
    }
  }
  send();
}
