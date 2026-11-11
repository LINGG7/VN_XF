import fs from 'node:fs/promises';
import { FileBlob, SpreadsheetFile } from '@oai/artifact-tool';

const dir = 'E:/Unity Projects/VN_XF/outputs/restore-home-talk-20261106';
const root = 'E:/Unity Projects/VN_XF/Assets/Resources/VNovelizerRes/ExcelVNScripts';
const target = await SpreadsheetFile.importXlsx(await FileBlob.load(`${root}/家中谈话（下） (1).xlsx`));
const sheet = target.worksheets.getItem('致永不重启的夏夜_家中谈话（下） (1)');
const before = sheet.getRange('A1:L94').values;
const columns = ['A','B','C','D','E','F','G','H','I','J','K','L'];
const changes = JSON.parse(await fs.readFile(`${dir}/canonical-changes.json`,'utf8'));
if (process.argv[2] === 'preview') {
  console.log((await target.inspect({kind:'sheet',include:'id,name',maxChars:1500})).ndjson);
  const png = await target.render({sheetName:sheet.name,range:'A2:K7',scale:1,format:'png'});
  await fs.writeFile(`${dir}/before.png`,new Uint8Array(await png.arrayBuffer()));
  console.log(JSON.stringify(changes));
} else if (process.argv[2] === 'edit') {
  if (changes.length !== 16) throw new Error(`Expected 16 edits, got ${changes.length}`);
  for (const c of changes) sheet.getRange(c.cell).values = [[c.after]];
  target.recalculate();
  const after = sheet.getRange('A1:L94').values;
  const allowed = new Map(changes.map(c=>[c.cell,c]));
  for(let r=0;r<before.length;r++) for(let c=0;c<12;c++) {
    const addr=`${columns[c]}${r+1}`;
    const expected = allowed.has(addr) ? allowed.get(addr).after : before[r][c];
    if ((after[r][c] ?? '') !== (expected ?? '')) throw new Error(`Unexpected change at ${addr}`);
  }
  const png = await target.render({sheetName:sheet.name,range:'A2:K7',scale:1,format:'png'});
  await fs.writeFile(`${dir}/after.png`,new Uint8Array(await png.arrayBuffer()));
  await (await SpreadsheetFile.exportXlsx(target)).save(`${dir}/authored.xlsx`);
  console.log(`Verified and authored ${changes.length} cells.`);
}
