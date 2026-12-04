import {AbsoluteFill, Img, interpolate, staticFile} from 'remotion';

export type Panel = 'kingdom' | 'god' | 'party' | 'wizard';
const cameras: Record<Panel, {x: [number, number]; y: [number, number]; zoom: [number, number]}> = {
  kingdom: {x: [-80, -18], y: [45, 45], zoom: [1, 1.035]},
  god: {x: [-36, -84], y: [-210, -710], zoom: [1.03, 1.06]},
  party: {x: [-45, -75], y: [-350, -440], zoom: [1, 1.025]},
  wizard: {x: [-45, -95], y: [-240, -700], zoom: [1, 1.065]},
};

export const Art = ({panel, progress = 0}: {panel: Panel; progress?: number}) => {
  const camera = cameras[panel];
  const p = Math.max(0, Math.min(progress, 1));
  const x = interpolate(p, [0, 1], camera.x);
  const y = interpolate(p, [0, 1], camera.y);
  const zoom = interpolate(p, [0, 1], camera.zoom);
  return <AbsoluteFill style={{overflow: 'hidden', backgroundColor: '#11100f'}}>
    <Img src={staticFile(`${panel}.jpg`)} style={{position: 'absolute', width: 2000, maxWidth: 'none', left: x, top: y, transform: `scale(${zoom})`, transformOrigin: '55% 25%', filter: 'contrast(1.04)'}} />
    <AbsoluteFill style={{background: 'radial-gradient(ellipse at 50% 44%, transparent 32%, rgba(0,0,0,.13) 78%, rgba(0,0,0,.48) 110%)'}} />
  </AbsoluteFill>;
};

export const FilmFinish = () => <AbsoluteFill style={{pointerEvents: 'none'}}>
  <div style={{position: 'absolute', top: 0, left: 0, width: '100%', height: 48, backgroundColor: '#090909'}} />
  <div style={{position: 'absolute', bottom: 0, left: 0, width: '100%', height: 48, backgroundColor: '#090909'}} />
</AbsoluteFill>;
