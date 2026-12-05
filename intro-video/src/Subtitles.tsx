import type {Caption} from '@remotion/captions';
import {loadFont} from '@remotion/fonts';
import {staticFile, useCurrentFrame, useVideoConfig} from 'remotion';

loadFont({family: 'Open Sans', url: staticFile('OpenSans-Variable.ttf'), weight: '600', display: 'block'});

export const Subtitles = ({captions}: {captions: Caption[]}) => {
  const frame = useCurrentFrame();
  const {fps} = useVideoConfig();
  const ms = frame / fps * 1000;
  const active = captions.find(caption => ms >= caption.startMs && ms < caption.endMs);
  if (!active) return null;
  return <div style={{position: 'absolute', bottom: 83, left: 180, width: 1560, display: 'flex', justifyContent: 'center', pointerEvents: 'none'}}>
    <div style={{maxWidth: 1480, padding: '12px 28px 15px', backgroundColor: 'rgba(13,9,5,.78)', borderRadius: 7, color: '#fff8e7', fontFamily: 'Open Sans', fontWeight: 600, fontSize: 45, lineHeight: 1.4, textAlign: 'center', textShadow: '0 2px 4px #000', whiteSpace: 'pre-wrap'}}>{active.text}</div>
  </div>;
};
