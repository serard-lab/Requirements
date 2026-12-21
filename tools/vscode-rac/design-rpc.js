'use strict';
// JSON-RPC over the standard streams of rac design serve, each message after a Content-Length header, as the Language
// Server Protocol frames it. Without VS Code, so that node --test can talk to the real server. A server in the rac
// container reads the workspace at /work: paths, from mountedUris, maps the URIs of each message both ways.
const {spawn} = require('node:child_process');
const {mapStrings} = require('./design-model');

class Connection {
  constructor(command, args, cwd, output, paths) {
    this.paths = paths;
    this.pending = new Map();
    this.handlers = new Map();
    this.next = 0;
    this.buffer = Buffer.alloc(0);
    this.process = spawn(command, args, {cwd, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe']});
    this.process.stdout.on('data', data => this.read(data));
    this.process.stderr.on('data', data => output.debug(String(data).trimEnd()));
    this.exited = new Promise(resolve => this.process.on('exit', code => {
      for (const {reject} of this.pending.values()) reject(new Error('rac design serve stopped with exit code ' + code + '.'));
      this.pending.clear();
      resolve(code);
    }));
    this.process.on('error', error => output.error('Cannot start rac design serve: ' + error.message));
  }

  read(data) {
    this.buffer = Buffer.concat([this.buffer, data]);
    while (true) {
      const end = this.buffer.indexOf('\r\n\r\n');
      if (end < 0) return;
      const length = Number(/Content-Length:\s*(\d+)/i.exec(this.buffer.subarray(0, end).toString('ascii'))?.[1]);
      if (this.buffer.length < end + 4 + length) return;
      let message = JSON.parse(this.buffer.subarray(end + 4, end + 4 + length).toString('utf8'));
      if (this.paths) message = mapStrings(message, this.paths.fromServer);
      this.buffer = this.buffer.subarray(end + 4 + length);
      if (message.id !== undefined && this.pending.has(message.id)) {
        const {resolve, reject} = this.pending.get(message.id);
        this.pending.delete(message.id);
        if (message.error) reject(new Error(message.error.message));
        else resolve(message.result);
      } else if (message.method) this.handlers.get(message.method)?.(message.params);
    }
  }

  write(message) {
    if (this.paths) message = mapStrings(message, this.paths.toServer);
    const body = Buffer.from(JSON.stringify({jsonrpc: '2.0', ...message}), 'utf8');
    this.process.stdin.write('Content-Length: ' + body.length + '\r\n\r\n');
    this.process.stdin.write(body);
  }

  request(method, params) {
    const id = ++this.next;
    return new Promise((resolve, reject) => {
      this.pending.set(id, {resolve, reject});
      this.write({id, method, params});
    });
  }

  notify(method, params) { this.write({method, params}); }

  on(method, handler) { this.handlers.set(method, handler); }

  async dispose() {
    try {
      await Promise.race([this.request('shutdown', null), new Promise(resolve => setTimeout(resolve, 2000))]);
      this.notify('exit', null);
    } catch { /* already stopped */ }
    setTimeout(() => this.process.kill(), 3000).unref();
  }
}

module.exports = {Connection};
