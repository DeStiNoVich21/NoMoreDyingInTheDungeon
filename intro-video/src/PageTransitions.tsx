import {AbsoluteFill, interpolate, useCurrentFrame} from 'remotion';
import {Art} from './Art';
const clamp = {extrapolateLeft: 'clamp', extrapolateRight: 'clamp'} as const;

function tornHole(progress: number) {
  const points = Array.from({length: 96}, (_, i) => {
    const angle = i / 96 * Math.PI * 2;
    const serration = 1 + Math.sin(i * 19.71) * .055 + Math.sin(i * 4.31) * .035;
    const radius = progress * 1700 * serration;
    return `${960 + Math.cos(angle) * radius},${540 + Math.sin(angle) * radius * .73}`;
  });
  return `M ${points.join(' L ')} Z`;
}

export const Rupture = () => {
  const frame = useCurrentFrame();
  const p = interpolate(frame, [0, 15], [0, 1], clamp);
  const path = tornHole(p ** 1.45);
  return <AbsoluteFill>
    <Art panel="god" progress={0} />
    <AbsoluteFill style={{clipPath: `path(evenodd, 'M -300 -300 H 2220 V 1380 H -300 Z ${path}')`, transform: `scale(${1 + p * .075}) rotate(${p * .6}deg)`}}>
      <Art panel="kingdom" progress={1} />
    </AbsoluteFill>
    <svg viewBox="0 0 1920 1080" style={{position: 'absolute', width: '100%', height: '100%', overflow: 'visible'}}>
      <path d={path} fill="none" stroke="#151012" strokeWidth={22} />
      <path d={path} fill="none" stroke="#d5c8b5" strokeWidth={5} />
      <path d={path} fill="none" stroke="#f4efe5" strokeWidth={2} />
    </svg>
  </AbsoluteFill>;
};

export const PageTurn = () => {
  const frame = useCurrentFrame();
  const p = interpolate(frame, [0, 35], [0, 1], clamp);
  const edge = 1920 * (1 - p);
  const curl = Math.sin(p * Math.PI) * 170;
  return <AbsoluteFill>
    <Art panel="party" progress={0} />
    <AbsoluteFill style={{clipPath: `polygon(0 0, ${edge}px 0, ${Math.max(0, edge - curl)}px 1080px, 0 1080px)`}}><Art panel="god" progress={1} /></AbsoluteFill>
    <div style={{position: 'absolute', left: edge - curl, top: -40, width: curl + 2, height: 1170, transform: 'skewX(-8deg)', transformOrigin: 'top', background: 'linear-gradient(90deg, #423d36, #d1c6b5 22%, #f2eadc 58%, #a99a83)', boxShadow: '24px 0 40px rgba(0,0,0,.7)', opacity: p > .98 ? 0 : 1}} />
  </AbsoluteFill>;
};

function burnHole(cx: number, cy: number, radius: number, seed: number) {
  const points = Array.from({length: 100}, (_, i) => {
    const angle = i / 100 * Math.PI * 2;
    const r = radius * (1 + Math.sin(i * .41 + seed) * .08 + Math.sin(i * 1.81 + seed) * .027 + Math.sin(i * .17) * .1);
    return [cx + Math.cos(angle) * r, cy + Math.sin(angle) * r];
  });
  const mid = (a: number[], b: number[]) => `${(a[0]+b[0])/2} ${(a[1]+b[1])/2}`;
  return `M ${mid(points[99], points[0])} ` + points.map((point, i) => `Q ${point.join(' ')} ${mid(point, points[(i+1)%100])}`).join(' ') + ' Z';
}

export const BurnPage = () => {
  const frame = useCurrentFrame();
  const p = interpolate(frame, [0, 65], [0, 1], clamp);
  const holes = [burnHole(1680, 140, p ** 1.25 * 2200, 2), burnHole(110, 990, Math.max(0, p-.12) ** 1.2 * 2100, 7)];
  const maskSvg = `<svg xmlns="http://www.w3.org/2000/svg" width="1920" height="1080" viewBox="0 0 1920 1080"><rect width="1920" height="1080" fill="white"/>${holes.map(d => `<path d="${d}" fill="black"/>`).join('')}</svg>`;
  const mask = `url("data:image/svg+xml,${encodeURIComponent(maskSvg)}")`;
  return <AbsoluteFill>
    <Art panel="wizard" progress={0} />
    <AbsoluteFill style={{maskImage: mask, maskMode: 'luminance', maskSize: '100% 100%'}}><Art panel="wizard" progress={1} /><AbsoluteFill style={{backgroundColor: '#090606', opacity: .43}} /></AbsoluteFill>
    <svg viewBox="0 0 1920 1080" style={{position: 'absolute', width: '100%', height: '100%'}}>
      <defs><filter id="ember-glow"><feGaussianBlur stdDeviation="9" /></filter></defs>
      {holes.map((path, i) => <g key={i}>
        <path d={path} stroke="#ff6a15" strokeWidth="44" fill="none" opacity=".65" filter="url(#ember-glow)" />
        <path d={path} stroke="#170a03" strokeWidth="24" fill="none" />
        <path d={path} stroke="#a83d0c" strokeWidth="12" fill="none" />
        <path d={path} stroke="#ff9d36" strokeWidth={4 + Math.sin(frame * 1.7) * 1.4} fill="none" />
        <path d={path} stroke="#fff0c0" strokeWidth="1.4" fill="none" />
      </g>)}
      {Array.from({length: 62}, (_, i) => {
        const age = (frame + i * 11) % 43;
        const angle = i * 2.399;
        const radius = p ** 1.25 * 2200;
        const y = 140 + Math.sin(angle) * radius - age * 3;
        const x = 1680 + Math.cos(angle) * radius + age * 2;
        return <circle key={i} cx={x} cy={y} r={1 + (i % 3)} fill={i % 2 ? '#ffb047' : '#ffebbd'} opacity={Math.max(0, 1 - age / 43)} />;
      })}
    </svg>
  </AbsoluteFill>;
};
