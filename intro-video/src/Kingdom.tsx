import {AbsoluteFill, interpolate, useCurrentFrame} from 'remotion';
import {Art} from './Art';
import timing from './timing.json';
import captions from './captions.json';
import {Subtitles} from './Subtitles';
export const Kingdom = () => {
  const frame = useCurrentFrame();
  return <AbsoluteFill>
    <Art panel="kingdom" progress={frame / timing.kingdom} />
    <AbsoluteFill style={{backgroundColor: '#090909', opacity: interpolate(frame, [0, 36], [1, 0], {extrapolateRight: 'clamp'})}} />
    <Subtitles captions={captions[0]} />
  </AbsoluteFill>;
};
