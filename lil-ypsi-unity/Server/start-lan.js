// Starts both servers for playing at home: the web page on port 8125 and the multiplayer relay on port 8126.
//   node start-lan.js            (shows Builds/Web)
//   node start-lan.js <folder>   (shows another build)
'use strict';
const path = require('path');
process.argv[2] = process.argv[2] || path.join(__dirname, '..', 'Builds', 'Web');
process.argv[3] = process.argv[3] || '8125';
require('./relay.js').start();
require('./web.js');
