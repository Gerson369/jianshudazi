// Only injected by the Linux --smoke launcher inside an isolated X display.
(() => {
  const flags = new Set();
  const wait = () => {
    const canvas = document.querySelector('#play');
    if (!window.buddyReady || !canvas || typeof window.buddyInput !== 'function') {
      setTimeout(wait, 25);
      return;
    }
    const frame = canvas.getContext('2d');
    const orangePixels = () => {
      const x = Math.floor(canvas.width * .052), y = Math.floor(canvas.height * .63);
      const pixels = frame.getImageData(x, y, Math.floor(canvas.width * .74), Math.floor(canvas.height * .32)).data;
      let count = 0;
      for (let i = 0; i < pixels.length; i += 4) {
        if (Math.abs(pixels[i] - 241) < 5 && Math.abs(pixels[i+1] - 160) < 6 &&
            Math.abs(pixels[i+2] - 82) < 6 && pixels[i+3] > 230) count++;
      }
      return count;
    };
    let baseline = orangePixels();
    const send = window.buddyInput;
    window.buddyInput = event => {
      const result = send(event);
      if (event.kind === 'key' && event.code === 'Space') flags.add(event.down ? 'press' : 'release');
      if (event.kind === 'pointer') {
        if (event.x > .55 && event.y > .5) flags.add('motion');
        if (event.buttons === 1) flags.add('left');
        if (event.buttons === 2) flags.add('right');
      }
      if (event.kind === 'wheel') flags.add(event.dy < 0 ? 'up' : 'down');
      return result;
    };
    const reportKeyboard = () => window.webkit.messageHandlers.native.postMessage(
      'keybuddy-smoke-layout-' + canvas.dataset.keyboardTemplate);
    reportKeyboard();
    new MutationObserver(reportKeyboard).observe(canvas, {
      attributes: true, attributeFilter: ['data-keyboard-template']
    });
    const check = () => {
      if (flags.has('press') && orangePixels() > baseline + 12) flags.add('paint');
      if (flags.size === 8) window.webkit.messageHandlers.native.postMessage('keybuddy-smoke-passed');
      else requestAnimationFrame(check);
    };
    requestAnimationFrame(check);
  };
  wait();
})();
