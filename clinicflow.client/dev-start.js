const { spawn } = require('child_process');
const path = require('path');
const { main: ensureHttpsCert } = require('./aspnetcore-https');

process.env.npm_package_name = process.env.npm_package_name || 'clinicflow.client';

const certExit = ensureHttpsCert();
if (certExit !== 0) {
  process.exit(certExit);
}

const isWin = process.platform === 'win32';
const baseFolder =
  process.env.APPDATA && process.env.APPDATA !== ''
    ? path.join(process.env.APPDATA, 'ASP.NET', 'https')
    : path.join(process.env.HOME || '', '.aspnet', 'https');

const certFile = path.join(baseFolder, `${process.env.npm_package_name}.pem`);
const keyFile = path.join(baseFolder, `${process.env.npm_package_name}.key`);
const ngCli = path.join(__dirname, 'node_modules', '@angular', 'cli', 'bin', 'ng.js');

const child = spawn(
  process.execPath,
  [
    '--no-maglev',
    ngCli,
    'serve',
    '--ssl',
    '--ssl-cert',
    certFile,
    '--ssl-key',
    keyFile,
    `--host=${isWin ? 'localhost' : '127.0.0.1'}`
  ],
  { stdio: 'inherit' }
);

const forwardSignal = (sig) => {
  if (!child.killed) {
    child.kill(sig);
  }
};

process.on('SIGINT', () => forwardSignal('SIGINT'));
process.on('SIGTERM', () => forwardSignal('SIGTERM'));

child.on('exit', (code, signal) => {
  if (signal) {
    process.kill(process.pid, signal);
    return;
  }
  process.exit(code ?? 0);
});
