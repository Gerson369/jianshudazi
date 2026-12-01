const atlasScale = 2;
const dialSteps = 40;

function tile(c, atlas, sx, sy, w, h, x, y) {
  c.drawImage(atlas, sx*atlasScale, sy*atlasScale, w*atlasScale, h*atlasScale, x, y, w, h);
}

function drawRadioTop(c, atlas, motion) {
  // Keep the two handle mounts still as its projection foreshortens above their shared pivot.
  c.save(); c.translate(0, 160);
  const rock = motion.rock;
  const handleHeight = Math.cos((21 + 17*rock) * Math.PI/180) / Math.cos(21*Math.PI/180);
  c.transform(1, 0, .027*rock, handleHeight, 0, 0);
  tile(c, atlas, 0, 194, 308, 72, 158, -72);
  c.restore();

  c.save(); c.translate(492, 155);
  const mastHeight = Math.cos((23 + 22*rock) * Math.PI/180) / Math.cos(23*Math.PI/180);
  c.rotate((2*motion.antenna + 5*rock) * Math.PI/180);
  c.scale(1, mastHeight);
  c.translate(-492, -155);
  const travel = 37 * motion.antenna;
  // The thinner sections slide along the slanted mast, behind each wider sleeve.
  tile(c, atlas, 312, 194, 62, 64, 467-.094*travel, 8+travel);
  tile(c, atlas, 380, 194, 62, 30, 467-.047*travel, 68+.5*travel);
  tile(c, atlas, 448, 194, 62, 65, 467, 93);
  c.restore();
  tile(c, atlas, 0, 0, 640, 192, 0, 0);
}

function drawDial(c, atlas, tune, radio) {
  const position = Math.max(0, Math.min(dialSteps, (tune+1)*dialSteps/2));
  const index = Math.floor(position), blend = position - index;
  const frame = radio
    ? n => tile(c, atlas, n%16*79, 488+Math.floor(n/16)*81, 77, 80, 423, 280)
    : n => tile(c, atlas, n%11*112, 266+Math.floor(n/11)*55, 110, 54, 444, 100);
  frame(index);
  if (blend > 0) {
    c.save(); c.globalAlpha *= blend; frame(index+1); c.restore();
  }
}

export function drawMechanicalBody(c, art, skin, motion) {
  const image = art[skin], atlas = art['mechanical-body-parts'];
  const split = 191 * image.height / 640;
  c.drawImage(image, 0, split, image.width, image.height-split, 0, 191, 640, 449);
  if (skin === 'radio') {
    drawRadioTop(c, atlas, motion);
    drawDial(c, atlas, motion.tune, true);
    tile(c, atlas, 632, 194, 11, 18, 456, 299);
    c.save(); c.translate(461.4,319.5); c.rotate(motion.tune * 64 * Math.PI/180);
    tile(c, atlas, 650, 194, 11, 18, 456-461.4, 299-319.5); c.restore();
  } else {
    tile(c, atlas, 520, 194, 108, 65, 85, 96+9*motion.shutter);
    tile(c, atlas, 640, 0, 640, 192, 0, 0);
    drawDial(c, atlas, motion.tune, false);
  }
}

