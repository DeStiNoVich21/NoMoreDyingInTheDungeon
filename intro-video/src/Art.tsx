import {AbsoluteFill, Img, interpolate, staticFile} from 'remotion';

export type Panel = 'kingdom' | 'god' | 'party' | 'wizard';
const cameras: Record<Panel, {x: [number, number]; y: [number, number]; zoom: [number, number]}> = {
  kingdom: {x: [-65, -25], y: [0, 0], zoom: [1, 1.025]},
  god: {x: [-20, -65], y: [-15, -25], zoom: [1, 1.045]},
  party: {x: [-40, -35], y: [-20, -25], zoom: [1, 1.02]},
  wizard: {x: [-35, -100], y: [-20, -25], zoom: [1, 1.12]},
};

export const Art = ({panel, progress = 0}: {panel: Panel; progress?: number}) => {
  const camera = cameras[panel];
  const p = Math.max(0, Math.min(progress, 1));
  const x = interpolate(p, [0, 1], camera.x);
  const y = interpolate(p, [0, 1], camera.y);
  const zoom = interpolate(p, [0, 1], camera.zoom);
  return <AbsoluteFill style={{overflow: 'hidden', backgroundColor: '#11100f'}}>
    <Img src={staticFile(`${panel}-v2.png`)} style={{position: 'absolute', width: 2000, maxWidth: 'none', left: x, top: y, transform: `scale(${zoom})`, transformOrigin: '55% 50%'}} />
    <AbsoluteFill style={{background: 'radial-gradient(ellipse at 50% 44%, transparent 32%, rgba(0,0,0,.13) 78%, rgba(0,0,0,.48) 110%)'}} />
  </AbsoluteFill>;
};

export const FilmFinish = () => <AbsoluteFill style={{pointerEvents: 'none', boxShadow: 'inset 0 0 75px rgba(15,8,2,.18)'}} />;
