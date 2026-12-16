import React from 'react';
import classNames from 'classnames';
import LitegraphFlex from '../flex/Flex';
import LitegraphText from '../typograpghy/Text';
import styles from './pageContainer.module.scss';
import { Content } from 'antd/es/layout/layout';

const PageContainer = ({
  children,
  className,
  withoutWhiteBG = false,
  id,
  pageTitle,
  pageTitleRightContent,
  fill = false,
}: {
  children: React.ReactNode;
  className?: string;
  withoutWhiteBG?: boolean;
  id?: string;
  pageTitle?: React.ReactNode;
  pageTitleRightContent?: React.ReactNode;
  showGraphSelector?: boolean;
  /** Fill the height below the header instead of growing with the content (children can use `flex: 1`). */
  fill?: boolean;
}) => {
  return (
    <Content
      className={classNames(
        className,
        !withoutWhiteBG && styles.pageContainer,
        fill && styles.fill
      )}
      id={id}
    >
      {(pageTitle || pageTitleRightContent) && (
        <>
          <LitegraphFlex
            className={styles.pageTitleContainer}
            wrap
            gap="small"
            align="center"
            justify="space-between"
            style={{ padding: '16px 24px' }}
          >
            <LitegraphText fontSize={16} weight={600} data-testid="heading">
              {pageTitle}
            </LitegraphText>
            {pageTitleRightContent}
          </LitegraphFlex>
        </>
      )}
      <div className={styles.pageContent}>{children}</div>
    </Content>
  );
};

export default PageContainer;
