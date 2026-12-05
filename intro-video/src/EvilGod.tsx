import {AbsoluteFill, useCurrentFrame} from 'remotion';
import {Art} from './Art';
import timing from './timing.json';
import captions from './captions.json';
import {Subtitles} from './Subtitles';
export const EvilGod = () => {
  const frame = useCurrentFrame();
  return <AbsoluteFill><Art panel="god" progress={frame / timing.god} /><Subtitles captions={captions[1]} /></AbsoluteFill>;
};
